using System;

namespace ClientPlugin.Flight;

/// <summary>Why a flight must stop at once.</summary>
internal enum StopReason
{
    None, Emergency, StopButton, OffLine, Rotated, TooFast, WrongWay, MotherMoved, PilotInCockpit,
    TimeLimit, Obstacle, DisconnectFailed, ParkingBrakeOn, SteeringModeActive, DampenersOff, NoThrust,
    GyroLost, ShipLost, WorldSaving, WorldClosing, TurnFailed, Error
}

/// <summary>One straight stretch: how long, how fast, and the speed that stops the flight.</summary>
internal readonly record struct LegProfile(double Length, double SpeedCap, double AbortSpeed);

/// <summary>Limits agreed with Lone on 2026-11-26 (starting values, not tuned) and controller constants.</summary>
internal static class FlightLimits
{
    public const double MaxSideDrift = 0.3;       // m from the straight line
    public const double MaxRotationDegrees = 3;
    public const double MaxMotherSpeed = 0.1;     // m/s
    public const double ObstacleMargin = 5;       // m beyond the braking distance

    // Controller (not part of the agreed limits).
    public const double MaxPlannedAcceleration = 0.25; // m/s2, for speeding up and for the braking curve (light ship)
    public const double PlanShare = 0.8;             // a heavy ship plans with this part of what MaxInput can give
    public const double SimulationStep = 1.0 / 60;   // s, one game physics step (matches the logged start push)
    public const double MaxCorrection = 0.5;         // m/s2
    public const double SpeedGain = 2.0;             // 1/s
    public const double ArriveDistance = 0.05;       // m
    public const double CreepSpeed = 0.1;            // m/s, so the last centimetres do not take for ever
    public const double MaxInput = 0.3;              // hard ceiling on thrust share
    /// <summary>Dampeners take over an axis when its input is 0.001 or less, so a moving ship never gets less than this.</summary>
    public const float MinInput = 0.0011f;
    public const double StoppedSpeed = 0.02;         // m/s
    public const double WrongWayDistance = 0.3;      // m backwards from the start

    // Start push. The game zeroes every WORLD velocity axis below MovementDefinition.MinSpeed after each thrust step,
    // so a gentle start from rest builds up nothing. One strong step gets the axes over that limit.
    public const float StartPushInput = 1.0f;
    public const double StartPushSpeed = 0.05;       // m/s along the line; then normal control takes over
    public const double StartPushMaxSeconds = 0.25;  // give up the push after this, whatever the speed

    // Sideways correction back to the line, per side axis.
    public const double SideEngageOffset = 0.05;     // m
    public const double SideReleaseOffset = 0.02;    // m
    public const double SideReleaseSpeed = 0.02;     // m/s
    public const double SideOffsetGain = 4.0;        // 1/s2
    public const double SideSpeedGain = 4.0;         // 1/s
    public const double SideMaxAcceleration = 0.6;   // m/s2

    /// <summary>Twice the expected flight time plus 10 s.</summary>
    public static double TimeLimit(in LegProfile leg, double planned)
    {
        var expected = leg.Length / leg.SpeedCap + leg.SpeedCap / planned;
        return 2 * expected + 10;
    }

    // Turn on the spot (gyroscopes). Starting values, not tuned.
    public const double TurnMaxRate = 0.3;             // rad/s
    public const double TurnGain = 0.8;                // 1/s: wanted rate = gain x angle left, up to the maximum
    public const double TurnDoneDegrees = 0.5;
    public const double TurnDoneRate = 0.01;           // rad/s
    public const double TurnWrongWayDegrees = 15;      // the angle left grew this much: stop
    public const double TurnMaxDrift = 10;             // m
    public const double TurnTimeLimit = 60;            // s
}

/// <summary>Where the miner is relative to its straight line.</summary>
internal readonly record struct FlightSample(
    double Along, double SpeedAlong, double Speed, double SideDrift, double RotationDegrees, double MotherSpeed, double Seconds);

/// <summary>Pure control and safety maths (no game types).</summary>
internal static class FlightMath
{
    /// <summary>
    /// The acceleration to plan speed and braking with, from the ship's mass and its normal thrust forwards and back.
    /// Braking thrust is stronger in game (about 2x in one logged flight); the plan does not count on that.
    /// </summary>
    public static double PlanAcceleration(double mass, double thrustForward, double thrustBack) =>
        Math.Min(FlightLimits.MaxPlannedAcceleration,
            FlightLimits.PlanShare * FlightLimits.MaxInput * Math.Min(thrustForward, thrustBack) / mass);

    public static StopReason CheckLimits(in FlightSample s, in LegProfile leg, double planned)
    {
        if (!double.IsFinite(s.Along + s.SpeedAlong + s.Speed + s.SideDrift + s.RotationDegrees + s.MotherSpeed)) return StopReason.Error;
        if (s.MotherSpeed > FlightLimits.MaxMotherSpeed) return StopReason.MotherMoved;
        if (s.Speed > leg.AbortSpeed) return StopReason.TooFast;
        if (s.SideDrift > FlightLimits.MaxSideDrift) return StopReason.OffLine;
        if (s.RotationDegrees > FlightLimits.MaxRotationDegrees) return StopReason.Rotated;
        if (s.Along < -FlightLimits.WrongWayDistance) return StopReason.WrongWay;
        if (s.Seconds > FlightLimits.TimeLimit(leg, planned)) return StopReason.TimeLimit;
        return StopReason.None;
    }

    public static double TargetSpeed(double remaining, double speedCap, double planned)
    {
        if (remaining <= FlightLimits.ArriveDistance) return 0;
        var curve = Math.Sqrt(2 * planned * remaining);
        return Math.Min(speedCap, Math.Max(FlightLimits.CreepSpeed, curve));
    }

    /// <summary>True while the target speed is falling along the braking curve.</summary>
    public static bool IsBraking(double remaining, double speedCap, double planned) =>
        Math.Sqrt(2 * planned * Math.Max(0, remaining)) < speedCap;

    public static double BrakingDistance(double speed, double planned) => speed * speed / (2 * planned);

    /// <summary>Wanted acceleration along the line, in m/s2.</summary>
    public static double Acceleration(double remaining, double speedAlong, double speedCap, double planned)
    {
        var target = TargetSpeed(remaining, speedCap, planned);
        var feedForward = IsBraking(remaining, speedCap, planned) && speedAlong > FlightLimits.CreepSpeed ? -planned : 0;
        var wanted = feedForward + FlightLimits.SpeedGain * (target - speedAlong);
        return Math.Clamp(wanted, -FlightLimits.MaxCorrection, planned);
    }

    /// <summary>
    /// True when the planned braking can no longer stop in time (the stop point moved closer). Then the input goes to
    /// zero and the dampeners brake with all they have.
    /// </summary>
    public static bool MustBrakeHard(double remaining, double speedAlong) =>
        speedAlong > FlightLimits.CreepSpeed && BrakingDistance(speedAlong, FlightLimits.MaxCorrection) >= remaining;

    /// <summary>
    /// Wanted acceleration on one side axis, in m/s2. Not engaged means zero input, which leaves that axis to the
    /// dampeners. <paramref name="engaged"/> keeps the state between steps.
    /// </summary>
    public static double SideAcceleration(double offset, double speed, ref bool engaged)
    {
        if (!engaged) engaged = Math.Abs(offset) > FlightLimits.SideEngageOffset;
        else if (Math.Abs(offset) < FlightLimits.SideReleaseOffset && Math.Abs(speed) < FlightLimits.SideReleaseSpeed) engaged = false;
        if (!engaged) return 0;
        var wanted = -FlightLimits.SideOffsetGain * offset - FlightLimits.SideSpeedGain * speed;
        return Math.Clamp(wanted, -FlightLimits.SideMaxAcceleration, FlightLimits.SideMaxAcceleration);
    }

    /// <summary>
    /// Thrust share along the travel axis, positive = forwards. Never inside the dampener dead band while flying.
    /// Returns false when there is no thrust in the needed direction.
    /// </summary>
    public static bool TryInput(double acceleration, double mass, double thrustForward, double thrustBack, out float input)
    {
        input = 0;
        var thrust = acceleration >= 0 ? thrustForward : thrustBack;
        if (!(thrust > 0) || !(mass > 0)) return false;
        var share = Math.Clamp(acceleration * mass / thrust, -FlightLimits.MaxInput, FlightLimits.MaxInput);
        if (Math.Abs(share) < FlightLimits.MinInput) share = acceleration >= 0 ? FlightLimits.MinInput : -FlightLimits.MinInput;
        input = (float)share;
        return true;
    }
}
