using System;

namespace ClientPlugin.Flight;

internal enum StopReason
{
    None, Emergency, StopButton, OffLine, Rotated, TooFast, WrongWay, MotherMoved, PilotInCockpit,
    TimeLimit, Obstacle, DisconnectFailed, ParkingBrakeOn, SteeringModeActive, DampenersOff, NoThrust,
    GyroLost, ShipLost, WorldClosing, TurnFailed, BackOutBlocked, DockingFailed, Stuck, Error
}

/// <summary>One straight stretch. <c>MaxSeconds</c> replaces the calculated time limit, where rock sets the pace.</summary>
internal readonly record struct LegProfile(double Length, double SpeedCap, double AbortSpeed, double? MaxSeconds = null);

/// <summary>Flight limits (first values, not tuned) and controller constants.</summary>
internal static class FlightLimits
{
    public const double MaxSideDrift = 0.3;       // m from the straight line
    public const double MaxRotationDegrees = 3;
    /// <summary>Straight stretches hold their heading with the gyroscopes: turn speed per radian off, 1/s.</summary>
    public const double HeadingGain = 2;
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

    public const double SideEngageOffset = 0.05;     // m
    public const double SideReleaseOffset = 0.02;    // m
    public const double SideReleaseSpeed = 0.02;     // m/s
    public const double SideOffsetGain = 4.0;        // 1/s2
    public const double SideSpeedGain = 4.0;         // 1/s
    public const double SideMaxAcceleration = 0.6;   // m/s2

    // In rock (drilling and backing out).
    public const double NoProgressSeconds = 3;       // s
    public const double ProgressDistance = 0.1;      // m the ship must gain in that time
    public const double RestartPushWait = 0.5;       // s at a standstill before the start push is repeated

    /// <summary>The leg's own limit, or twice the expected flight time plus 10 s.</summary>
    public static double TimeLimit(in LegProfile leg, double planned)
    {
        if (leg.MaxSeconds is { } fixedLimit) return fixedLimit;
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

internal readonly record struct FlightSample(
    double Along, double SpeedAlong, double Speed, double SideDrift, double RotationDegrees, double MotherSpeed, double Seconds);

internal static class FlightMath
{
    /// <summary>
    /// Acceleration to plan with, from mass and thrust forwards and back. The game brakes harder (about 2x in one
    /// logged flight); the plan does not count on it.
    /// </summary>
    public static double PlanAcceleration(double mass, double thrustForward, double thrustBack) =>
        Math.Min(FlightLimits.MaxPlannedAcceleration,
            FlightLimits.PlanShare * FlightLimits.MaxInput * Math.Min(thrustForward, thrustBack) / mass);

    /// <param name="turnAllowance">How far the ship was already off its heading when the stretch began, in degrees.</param>
    public static StopReason CheckLimits(in FlightSample s, in LegProfile leg, double planned, double turnAllowance = 0)
    {
        if (!double.IsFinite(s.Along + s.SpeedAlong + s.Speed + s.SideDrift + s.RotationDegrees + s.MotherSpeed)) return StopReason.Error;
        if (s.MotherSpeed > FlightLimits.MaxMotherSpeed) return StopReason.MotherMoved;
        if (s.Speed > leg.AbortSpeed) return StopReason.TooFast;
        if (s.SideDrift > FlightLimits.MaxSideDrift) return StopReason.OffLine;
        if (s.RotationDegrees > FlightLimits.MaxRotationDegrees + turnAllowance) return StopReason.Rotated;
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

    /// <summary>Off the line or turned: in rock these come from contact, and getting free may help.</summary>
    public static bool IsContactLimit(StopReason reason) => reason is StopReason.OffLine or StopReason.Rotated;

    /// <summary>True while the target speed is falling along the braking curve.</summary>
    public static bool IsBraking(double remaining, double speedCap, double planned) =>
        Math.Sqrt(2 * planned * Math.Max(0, remaining)) < speedCap;

    public static double BrakingDistance(double speed, double planned) => speed * speed / (2 * planned);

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
