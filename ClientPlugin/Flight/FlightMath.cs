using Keen.VRage.Library.Mathematics;
using System;

namespace ClientPlugin.Flight;

internal enum StopReason
{
    None, Emergency, StopButton, OffLine, Rotated, TooFast, WrongWay, MotherMoved, PilotInCockpit,
    TimeLimit, Obstacle, DisconnectFailed, ParkingBrakeOn, SteeringModeActive, DampenersOff, NoThrust,
    GyroLost, ShipLost, WorldClosing, TurnFailed, BackOutBlocked, DockingFailed, Stuck, MinersWait, Blocked,
    NotMovingDocked, NotMovingNotDocked, HomeNoPowerDocked, HomeNoPowerNotDocked,
    CannotHoldDocked, CannotHoldNotDocked, ThrustersDidNotStart, Error
}

/// <summary>
/// One straight stretch. <c>MaxSeconds</c> replaces the calculated time limit, where rock sets the pace.
/// <c>MaxAcceleration</c>: the most this stretch plans with, in m/s2.
/// </summary>
internal readonly record struct LegProfile(double Length, double SpeedCap, double AbortSpeed, double? MaxSeconds = null,
    double MaxAcceleration = FlightLimits.MaxPlannedAcceleration);

/// <summary>Flight limits (first values, not tuned) and controller constants.</summary>
internal static class FlightLimits
{
    public const double MaxSideDrift = 0.3;       // m from the straight line
    /// <summary>
    /// With room on all sides the side limit grows to this (M1 and M2, 11 Dec: loaded ships drifted 0.3 m in 1.5 m of
    /// travel with 2 to 3 m of free room, and the flights stopped as blocked or off the line).
    /// </summary>
    public const double FreeSideDrift = 1.0;      // m from the straight line
    public const double FreeSideMargin = 0.5;     // m of the room that stays between the hull and the rock
    public const double FreeRoomInterval = 0.5;   // s between two looks at the room while over the normal limit
    public const double MaxRotationDegrees = 3;
    /// <summary>Straight stretches hold their heading with the gyroscopes: turn speed per radian off, 1/s.</summary>
    public const double HeadingGain = 2;
    public const double MaxMotherSpeed = 0.1;     // m/s
    public const double ObstacleMargin = 5;       // m beyond the braking distance
    public const double LegLogInterval = 0.1;      // s between the samples of a leg in the log
    public const double LegObstacleInterval = 0.1; // s between the looks ahead of a leg
    public const double LegHoldSeconds = 1;        // how long the ship must stand still to count as stopped

    // Controller (not part of the agreed limits).
    public const double MaxPlannedAcceleration = 0.25; // m/s2, speeding up and the braking curve; a leg may allow more
    public const double PlanShare = 0.8;             // a heavy ship plans with this part of what MaxInput can give
    public const double SimulationStep = 1.0 / 60;   // s, one game physics step (matches the logged start push)
    public const double MaxCorrection = 0.5;         // m/s2, at least; see FlightMath.BrakeLimit
    public const double SpeedGain = 2.0;             // 1/s
    public const double ArriveDistance = 0.05;       // m
    public const double CreepSpeed = 0.1;            // m/s, so the last centimetres do not take for ever
    public const double MaxInput = 0.3;              // thrust share ceiling for ships that are not heavy
    public const double MaxHeavyInput = 0.9;         // ceiling for a heavy ship, see InputCap
    /// <summary>
    /// The thrust share ceiling of one axis. A heavy ship needs a larger share than <see cref="MaxInput"/> to change
    /// its speed by more than the game's minimum speed per step (0.3 m/s2); without it no correction works.
    /// </summary>
    public static double InputCap(double mass, double thrust)
    {
        if (!(mass > 0) || !(thrust > 0)) return MaxInput;
        double needed = 1.1 * 0.3 * mass / thrust;
        return Math.Clamp(needed, MaxInput, MaxHeavyInput);
    }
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

    // A leg on which the ship turns while it flies (the way home). It is steered by its centre of mass.
    public const double TurningMaxSideDrift = 1;     // m from the straight line
    // After a world save the ship coasts and the dampeners stop it (M1, 3 Dec: 1.017 m off after 4.4 s at 3.7 m/s). It is steered back.
    public const double TurningResumeSideDrift = 4;  // m from the straight line, until it is back inside the normal limit

    // In rock (drilling and backing out).
    public const double NoProgressSeconds = 3;       // s
    public const double ProgressDistance = 0.1;      // m the ship must gain in that time
    public const double RestartPushWait = 0.5;       // s at a standstill before the start push is repeated

    /// <summary>The leg's own limit, or twice the expected flight time plus 10 s.</summary>
    public static double TimeLimit(in LegProfile leg, double planned)
    {
        if (leg.MaxSeconds is { } fixedLimit) return fixedLimit;
        double expected = leg.Length / leg.SpeedCap + leg.SpeedCap / planned;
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
    public static double PlanAcceleration(double mass, double thrustForward, double thrustBack,
        double most = FlightLimits.MaxPlannedAcceleration) =>
        Math.Min(most,
            FlightLimits.PlanShare * FlightLimits.MaxInput * Math.Min(thrustForward, thrustBack) / mass);

    /// <param name="turnAllowance">How far the ship was already off its heading when the stretch began, in degrees.</param>
    /// <param name="maxSide">The side drift that ends the leg; the normal limit if not given.</param>
    public static StopReason CheckLimits(in FlightSample s, in LegProfile leg, double planned, double turnAllowance = 0,
        double maxSide = FlightLimits.MaxSideDrift)
    {
        if (!double.IsFinite(s.Along + s.SpeedAlong + s.Speed + s.SideDrift + s.RotationDegrees + s.MotherSpeed)) return StopReason.Error;
        if (s.MotherSpeed > FlightLimits.MaxMotherSpeed) return StopReason.MotherMoved;
        if (s.Speed > leg.AbortSpeed) return StopReason.TooFast;
        if (s.SideDrift > maxSide) return StopReason.OffLine;
        if (s.RotationDegrees > FlightLimits.MaxRotationDegrees + turnAllowance) return StopReason.Rotated;
        if (s.Along < -FlightLimits.WrongWayDistance) return StopReason.WrongWay;
        if (s.Seconds > FlightLimits.TimeLimit(leg, planned)) return StopReason.TimeLimit;
        return StopReason.None;
    }

    /// <summary>
    /// The side drift a leg may have: the normal limit, or more when the room on the sides (metres to the nearest rock,
    /// <see cref="double.MaxValue"/> if the rays found none) leaves the margin.
    /// </summary>
    public static double SideLimit(double roomMetres) =>
        Math.Clamp(roomMetres - FlightLimits.FreeSideMargin, FlightLimits.MaxSideDrift, FlightLimits.FreeSideDrift);

    public static double TargetSpeed(double remaining, double speedCap, double planned)
    {
        if (remaining <= FlightLimits.ArriveDistance) return 0;
        double curve = Math.Sqrt(2 * planned * remaining);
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
        double target = TargetSpeed(remaining, speedCap, planned);
        double feedForward = IsBraking(remaining, speedCap, planned) && speedAlong > FlightLimits.CreepSpeed ? -planned : 0;
        double wanted = feedForward + FlightLimits.SpeedGain * (target - speedAlong);
        return Math.Clamp(wanted, -BrakeLimit(planned), planned);
    }

    /// <summary>The strongest braking the controller asks for: twice the planned one, and at least MaxCorrection.</summary>
    public static double BrakeLimit(double planned) => Math.Max(FlightLimits.MaxCorrection, 2 * planned);

    /// <summary>
    /// True when the planned braking can no longer stop in time (the stop point moved closer). Then the input goes to
    /// zero and the dampeners brake with all they have.
    /// </summary>
    public static bool MustBrakeHard(double remaining, double speedAlong,
        double planned = FlightLimits.MaxPlannedAcceleration) =>
        speedAlong > FlightLimits.CreepSpeed && BrakingDistance(speedAlong, BrakeLimit(planned)) >= remaining;

    /// <summary>
    /// Wanted acceleration on one side axis, in m/s2. Not engaged means zero input, which leaves that axis to the
    /// dampeners. <paramref name="engaged"/> keeps the state between steps.
    /// </summary>
    public static double SideAcceleration(double offset, double speed, ref bool engaged)
    {
        if (!engaged) engaged = Math.Abs(offset) > FlightLimits.SideEngageOffset;
        else if (Math.Abs(offset) < FlightLimits.SideReleaseOffset && Math.Abs(speed) < FlightLimits.SideReleaseSpeed) engaged = false;
        if (!engaged) return 0;
        double wanted = -FlightLimits.SideOffsetGain * offset - FlightLimits.SideSpeedGain * speed;
        return Math.Clamp(wanted, -FlightLimits.SideMaxAcceleration, FlightLimits.SideMaxAcceleration);
    }

    /// <summary>
    /// The acceleration back onto the line, for a leg that steers all axes all the time: from the way off the line and
    /// the speed across it, at most <see cref="FlightLimits.SideMaxAcceleration"/>.
    /// </summary>
    public static Vector3 SideCorrection(Vector3 offLine, Vector3 sideVelocity)
    {
        Vector3 wanted = -offLine * (float)FlightLimits.SideOffsetGain - sideVelocity * (float)FlightLimits.SideSpeedGain;
        float length = wanted.Length();
        return length > FlightLimits.SideMaxAcceleration
            ? wanted * (float)(FlightLimits.SideMaxAcceleration / length)
            : wanted;
    }

    /// <summary>
    /// Thrust share along the travel axis, positive = forwards. Never inside the dampener dead band while flying.
    /// The ceiling comes from the mass and thrust of this very step (<see cref="FlightLimits.InputCap"/>), so it follows
    /// cargo, added or lost engines and any ship alike: a light ship keeps 0.3, a heavy one gets what it needs to change
    /// its speed by more than the game's minimum. Returns false when there is no thrust in the needed direction.
    /// </summary>
    public static bool TryInput(double acceleration, double mass, double thrustForward, double thrustBack, out float input)
    {
        input = 0;
        double thrust = acceleration >= 0 ? thrustForward : thrustBack;
        if (!(thrust > 0) || !(mass > 0)) return false;
        double cap = FlightLimits.InputCap(mass, thrust);
        double share = Math.Clamp(acceleration * mass / thrust, -cap, cap);
        if (Math.Abs(share) < FlightLimits.MinInput) share = acceleration >= 0 ? FlightLimits.MinInput : -FlightLimits.MinInput;
        input = (float)share;
        return true;
    }
}
