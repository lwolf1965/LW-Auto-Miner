using System;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One straight stretch on which the ship turns to a wanted rotation while it flies, then stop. The line is flown by
/// the centre of mass, the point the ship turns around. As the thrust directions turn with the ship, the wanted
/// acceleration is taken into ship axes anew on every update. Anything in the way, rock too, fails it.
/// </summary>
internal sealed class TurningLeg
{
    private const double LogInterval = FlightLimits.LegLogInterval;
    private const double ObstacleInterval = FlightLimits.LegObstacleInterval;
    private const double HoldSeconds = FlightLimits.LegHoldSeconds;

    private readonly string tag;
    private readonly ShipInput input;
    private readonly CubeGridComponent grid;
    private readonly ObstacleCheck obstacles;
    private readonly Vector3 centre; // the centre of mass, in grid axes, as at the start
    private readonly Vector3 direction;
    private readonly Quaternion heading;
    private readonly LegProfile profile;
    private readonly Vector3D start;

    private Vector3 turnRate;
    private const double LegEndMargin = 1.5; // m beyond the end of the leg that the obstacle rays look
    private double planned;
    private double startTurn, leastTurn;
    private double seconds, stillSeconds, logAge, obstacleAge = ObstacleInterval; // check before the first thrust
    private bool pushing = true, turnLogged;
    private double pushSeconds;
    private double mostSide;
    private readonly LooseWatch loose = new();
    private readonly MinerWait minerWait = new(); // another miner is in the way: the ship stands until it is gone

    /// <param name="centre">The centre of mass in grid axes.</param>
    /// <param name="direction">The way the centre of mass flies, in world axes.</param>
    /// <param name="heading">The rotation to turn to on the way.</param>
    public TurningLeg(string tag, ShipInput input, ObstacleCheck obstacles, Vector3 centre, Vector3 direction,
        Quaternion heading, LegProfile profile)
    {
        this.tag = tag;
        this.input = input;
        grid = input.Grid;
        this.obstacles = obstacles;
        this.centre = centre;
        this.direction = direction;
        this.heading = heading;
        this.profile = profile;
        start = ShipAccess.GridTransform(grid).ToWorld(centre);
    }

    public double Length => profile.Length;
    public double Along { get; private set; }
    public bool Braking { get; private set; }

    private double SpeedCap => GapRules.SpeedCap(profile.SpeedCap, Along, 0, profile.SpeedCap, loose.Until,
        MiningScenario.LoosePassSpeed);

    public void Resumed()
    {
        if (Braking) return;
        pushing = true; // it ends at once if the ship still has speed
        pushSeconds = 0;
    }

    /// <summary>
    /// False without thrust in all six directions. The planned acceleration is that of the weakest one, so it holds at
    /// every rotation on the way.
    /// </summary>
    public bool TryBegin()
    {
        if (!ShipAccess.TryAllSteeringThrust(grid, out ShipThrust thrust, out double mass) ||
            thrust.FirstMissingDirection != null)
            return false;
        planned = FlightMath.PlanAcceleration(mass, thrust.Weakest, thrust.Weakest, profile.MaxAcceleration);
        startTurn = leastTurn = ShipAccess.AngleDegrees(ShipAccess.GridTransform(grid).Orientation, heading);
        FlightLog.Info($"{tag} TURNLEG length={profile.Length:0.0} m cap={profile.SpeedCap} abortSpeed={profile.AbortSpeed} " +
                       $"turn={startTurn:0.00} deg plannedAcceleration={planned:0.000} " +
                       $"timeLimit={FlightLimits.TimeLimit(profile, planned):0} s mass={mass:0} weakestThrust={thrust.Weakest:0}");
        FlightLog.Info($"{tag} TURNLEG direction in world axes = {Precise(direction)}; centre of mass {Precise(centre)}, " +
                       $"ship point {Precise(Ship.PointOf(grid))} (grid axes)");
        return true;
    }

    /// <summary>The ship at one update, as the leg sees it.</summary>
    private readonly record struct Moment(
        Quaternion Orientation, Vector3 Velocity, float SpeedAlong, Vector3 OffLine, double TurnLeft);

    public StepState Tick(double dt, double motherSpeed)
    {
        if (minerWait.Waiting) return WaitForMiner(dt);
        seconds += dt;
        Moment now = Measure();
        Vector3 readBack = input.Check();
        turnRate = Attitude.LocalRate(now.Orientation, heading, FlightLimits.HeadingGain, FlightLimits.TurnMaxRate);
        StopReason limit = LimitPassed(now, motherSpeed);
        if (limit != StopReason.None)
        {
            Log(now, readBack, force: true, dt);
            return StepState.Fail(limit);
        }
        NoteTurnDone(now.TurnLeft);

        StepState blocked = WatchAhead(dt, now);
        if (blocked.Failure != StopReason.None) return blocked;

        double remaining = profile.Length - Along;
        BrakeWhenThere(remaining, now);
        if (Braking) return BrakeToStand(now, readBack, dt);

        if (pushing && now.SpeedAlong < FlightLimits.StartPushSpeed && pushSeconds < FlightLimits.StartPushMaxSeconds)
            return Push(now, readBack, dt);
        pushing = false;

        StepState thrust = Thrust(now, remaining);
        Log(now, readBack, force: false, dt);
        return thrust;
    }

    private Moment Measure()
    {
        WorldTransform pose = ShipAccess.GridTransform(grid);
        Vector3 velocity = ShipAccess.Velocity(grid);
        Vector3 offset = WorldMath.Offset(start, pose.ToWorld(centre));
        Along = Vector3.Dot(offset, direction);
        Vector3 offLine = offset - direction.Times(Along);
        mostSide = Math.Max(mostSide, offLine.Length());
        return new Moment(pose.Orientation, velocity, Vector3.Dot(velocity, direction), offLine,
            ShipAccess.AngleDegrees(pose.Orientation, heading));
    }

    /// <summary>The line and turn limits of this leg, then the ones every stretch has.</summary>
    private StopReason LimitPassed(in Moment now, double motherSpeed)
    {
        if (!double.IsFinite(now.TurnLeft + now.OffLine.Length())) return StopReason.Error;
        if (now.OffLine.Length() > FlightLimits.TurningMaxSideDrift) return StopReason.OffLine;
        leastTurn = Math.Min(leastTurn, now.TurnLeft);
        if (now.TurnLeft > leastTurn + FlightLimits.TurnWrongWayDegrees) return StopReason.TurnFailed;
        FlightSample sample = new(Along, now.SpeedAlong, now.Velocity.Length(), SideDrift: 0, RotationDegrees: 0,
            motherSpeed, seconds);
        return FlightMath.CheckLimits(sample, profile, planned);
    }

    private void NoteTurnDone(double turnLeft)
    {
        if (turnLogged || turnLeft > FlightLimits.TurnDoneDegrees) return;
        turnLogged = true;
        FlightLog.Info($"{tag} TURNLEG turn done at along={Along:0.000} of {profile.Length:0.000}, t={seconds:0.0} s");
    }

    private StepState WatchAhead(double dt, in Moment now)
    {
        obstacleAge += dt;
        if (obstacleAge < ObstacleInterval || Braking) return StepState.Running;
        obstacleAge = 0;
        Vector3 leading = ShipAxes.MoveAxis(InShipAxes(direction, now.Orientation));
        double range = FlightMath.BrakingDistance(Math.Max(0, now.SpeedAlong), planned) + FlightLimits.ObstacleMargin;
        // Rock beyond the end of the leg is for the next leg to watch: a short leg near the rock must not stop for it
        // (Lone 9 Dec: M1 at its first stop, home point 4 m away, rock 5.9 m ahead).
        range = Math.Min(range, Math.Max(0, profile.Length - Along) + LegEndMargin);
        Sighting seen = obstacles.Find(leading, direction, range);
        loose.Note(tag, seen, Along, announce: true);
        if (seen.InTheWay is not { } hit) return StepState.Running;
        // Another miner in the way (two come home at once): wait, then go on. It does not end the flight.
        if (minerWait.TryBegin(tag, hit)) return StepState.Running;
        FlightLog.Info($"{tag} obstacle '{hit.Name}' at {hit.Distance:0.0} m, parts: {hit.Parts}");
        return StepState.Fail(StopReason.Obstacle, FlightText.Obstacle(hit.Name));
    }

    /// <summary>
    /// Input off (the dampeners hold the ship) while another miner is ahead; the turn to the wanted rotation goes on, and
    /// the time does not count for the leg.
    /// </summary>
    private StepState WaitForMiner(double dt)
    {
        input.Check();
        Quaternion orientation = ShipAccess.GridTransform(grid).Orientation;
        turnRate = Attitude.LocalRate(orientation, heading, FlightLimits.HeadingGain, FlightLimits.TurnMaxRate);
        if (!input.WriteTurn(turnRate)) return StepState.Fail(StopReason.TurnFailed);
        // Looking as far as the leg itself looks: a miner beyond the end of the leg is for the next leg to watch.
        double range = Math.Min(FlightLimits.ObstacleMargin + 5, Math.Max(0, profile.Length - Along) + LegEndMargin);
        switch (minerWait.Tick(tag, dt, () => obstacles.Find(ShipAxes.MoveAxis(InShipAxes(direction, orientation)),
                    direction, range)))
        {
            case MinerWaitVerdict.GaveUp:
                return StepState.Fail(StopReason.Obstacle, FlightText.Obstacle(minerWait.Name));
            case MinerWaitVerdict.Gone:
                obstacleAge = ObstacleInterval; // look at once, other things in the way still stop the flight
                Resumed();
                return StepState.Running;
            default:
                return StepState.Running;
        }
    }

    /// <summary>Arrived, or too close to brake gently: zero input, the dampeners stop the ship and hold it.</summary>
    private void BrakeWhenThere(double remaining, in Moment now)
    {
        if (Braking || (remaining > FlightLimits.ArriveDistance &&
                        !FlightMath.MustBrakeHard(remaining, now.SpeedAlong, planned)))
            return;
        Braking = true;
        FlightLog.Info($"{tag} input off: along={Along:0.000} stopAt={profile.Length:0.000} speed={now.Velocity.Length():0.000}");
    }

    private StepState BrakeToStand(in Moment now, Vector3 readBack, double dt)
    {
        if (!input.WriteTurn(turnRate)) return StepState.Fail(StopReason.TurnFailed);
        stillSeconds = now.Velocity.Length() <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
        bool stopped = stillSeconds >= HoldSeconds;
        Log(now, readBack, force: stopped, dt);
        if (!stopped) return StepState.Running;
        input.Write(Vector3.Zero); // ends the turn rate too
        FlightLog.Info($"{tag} TURNLEG ended at along={Along:0.000} of {profile.Length:0.000}, t={seconds:0.0} s, " +
                       $"turn left {now.TurnLeft:0.00} deg, most off the line {mostSide:0.000} m");
        return StepState.Done;
    }

    /// <summary>Strong thrust until the ship has some speed, see <see cref="FlightLimits.StartPushSpeed"/>.</summary>
    private StepState Push(in Moment now, Vector3 readBack, double dt)
    {
        pushSeconds += dt;
        Vector3 axis = ShipAxes.MoveAxis(InShipAxes(direction, now.Orientation));
        bool written = ShipAccess.TryInputVector(grid, axis, FlightLimits.StartPushInput, out Vector3 even) &&
                       ShipAccess.TryGameInput(grid, even, out Vector3 push) &&
                       input.WriteMoveAndTurn(push, turnRate);
        Log(now, readBack, force: true, dt);
        return written ? StepState.Running : StepState.Fail(StopReason.TurnFailed);
    }

    private StepState Thrust(in Moment now, double remaining)
    {
        double along = FlightMath.Acceleration(remaining, now.SpeedAlong, SpeedCap, planned);
        Vector3 sideVelocity = now.Velocity - direction * now.SpeedAlong;
        Vector3 wanted = direction * (float)along + FlightMath.SideCorrection(now.OffLine, sideVelocity);
        if (!ShipAccess.TryDriveInput(grid, InShipAxes(wanted, now.Orientation),
                InShipAxes(now.Velocity, now.Orientation), out Vector3 movement))
            return StepState.Fail(StopReason.NoThrust);
        return input.WriteMoveAndTurn(movement, turnRate)
            ? StepState.Running
            : StepState.Fail(StopReason.TurnFailed);
    }

    private static Vector3 InShipAxes(Vector3 world, Quaternion orientation) =>
        Vector3.Transform(world, Quaternion.Inverse(orientation));

    private static string Precise(Vector3 v) => $"({v.X:0.00000}, {v.Y:0.00000}, {v.Z:0.00000})";

    private void Log(in Moment now, Vector3 readBack, bool force, double dt)
    {
        logAge += dt;
        if (!force && logAge < LogInterval) return;
        logAge = 0;
        Vector3D pointNow = ShipAccess.ShipTransform(grid).Position;
        FlightLog.Sample($"{tag} t={seconds:0.00} along={Along:0.000} v={now.SpeedAlong:0.000} " +
                         $"speed={now.Velocity.Length():0.000} side={now.OffLine.Length():0.000} " +
                         $"turnLeft={now.TurnLeft:0.00} turn={turnRate} lastWritten={input.LastWritten} " +
                         $"readBack={readBack} shipPointFromStart={Precise(WorldMath.Offset(start, pointNow))} " +
                         $"worldVelocity={Precise(now.Velocity)}");
    }
}
