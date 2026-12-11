using System;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One straight stretch from where the ship is, along a world direction close to the thrust axis (a ship axis, or a
/// slanted one for a move across two of them), then stop. Without a rock
/// stand-off anything in the way fails it. With one, rock moves the stop point closer. In rock, rock is ignored and the
/// start push is repeated after a stand; other things still fail it.
/// </summary>
internal sealed class StraightLeg
{
    private const double LogInterval = FlightLimits.LegLogInterval;
    private const double ObstacleInterval = FlightLimits.LegObstacleInterval;
    private const double HoldSeconds = FlightLimits.LegHoldSeconds;

    private readonly string tag;
    private readonly ShipInput input;
    private readonly CubeGridComponent grid;
    private readonly ObstacleCheck obstacles;
    private readonly Vector3 axis;
    private readonly Vector3 direction;
    private readonly LegProfile profile;
    private readonly double? rockStandOff;
    private readonly bool inRock;
    private readonly WorldTransform start;
    private readonly Quaternion heading;
    private readonly double startTurn; // degrees off the heading when the stretch began

    private Vector3 turnRate;
    private bool turnFailed;
    private double stopAt;
    private double planned;
    private double seconds, stillSeconds, logAge, obstacleAge = ObstacleInterval; // check before the first thrust
    private bool pushing = true, sideAEngaged, sideBEngaged;
    private double pushSeconds;
    private int pushSteps;
    private double standSeconds;
    private double? rockAlong;
    private readonly LooseWatch loose = new();
    private readonly MinerWait minerWait = new(); // another miner is in the way: the ship stands until it is gone
    private double sideLimit = FlightLimits.MaxSideDrift, roomAge = FlightLimits.FreeRoomInterval, lastRoomSeconds, sideSpeed;
    private bool freeLogged;
    private string lastSideInput = "";

    public StraightLeg(string tag, ShipInput input, ObstacleCheck obstacles, Vector3 axis, Vector3 direction,
        LegProfile profile, double? rockStandOff, bool inRock = false, Quaternion? heading = null)
    {
        this.inRock = inRock;
        this.tag = tag;
        this.input = input;
        grid = input.Grid;
        this.obstacles = obstacles;
        this.axis = axis;
        this.direction = direction;
        this.profile = profile;
        this.rockStandOff = rockStandOff;
        start = ShipAccess.ShipTransform(grid);
        this.heading = heading ?? start.Orientation;
        startTurn = ShipAccess.AngleDegrees(start.Orientation, this.heading);
        stopAt = profile.Length;
    }

    /// <summary>Over these first metres the speed limit is lower: a gap starts with the ship still in its tunnel.</summary>
    public (double Distance, double SpeedCap)? SlowStart { get; init; }

    /// <summary>A second source of rock distances (the asteroid data): metres ahead of the ship's front, or null.</summary>
    public Func<double, double?> DataRock { get; init; }

    /// <summary>
    /// In rock: the off-line and rotation limits end the stretch (the ship brakes, <see cref="LimitHit"/> says which)
    /// instead of ending the flight.
    /// </summary>
    public bool ContactEndsLeg { get; init; }

    public StopReason LimitHit { get; private set; }

    /// <summary>
    /// Metres of room to the nearest rock on the sides of the ship (<see cref="double.MaxValue"/> if there is none), for a
    /// leg that may drift further than the normal limit where there is room. Without it the normal limit holds.
    /// </summary>
    public Func<double> SideRoom { get; init; }

    private double SpeedCap => GapRules.SpeedCap(profile.SpeedCap, Along, SlowStart?.Distance ?? 0,
        SlowStart?.SpeedCap ?? profile.SpeedCap, loose.Until, MiningScenario.LoosePassSpeed);

    public double Length => profile.Length;
    public double Along { get; private set; }
    public bool Braking { get; private set; }

    public bool Slowing { get; private set; }

    public int Restarts { get; private set; }

    /// <summary>How far the nearest rock seen is beyond the ship; null if the rays saw none.</summary>
    public double? RockAhead => rockAlong - Along;

    /// <summary>Input off; the leg is done when the ship stands.</summary>
    public void EndHere(string why)
    {
        if (Braking) return;
        Braking = true;
        stopAt = Along;
        FlightLog.Info($"{tag} input off, leg ended early ({why}): along={Along:0.000}");
    }

    /// <summary>On a way back: ends the leg when it makes no progress; true when it did so now.</summary>
    public bool EndIfBackBlocked(ProgressWatch progress, double dt)
    {
        if (Braking || !progress.Stalled(Along, dt)) return false;
        EndHere($"the way back is blocked after {Along:0.000} m");
        return true;
    }

    public void Resumed()
    {
        if (Braking) return;
        pushing = true; // it ends at once if the ship still has speed
        pushSeconds = 0;
        pushSteps = 0;
        standSeconds = 0;
    }

    /// <summary>False when there is no thrust along the leg.</summary>
    public bool TryBegin()
    {
        if (!ShipAccess.TryThrust(grid, axis, out double forward, out double back, out double mass)) return false;
        planned = FlightMath.PlanAcceleration(mass, forward, back, profile.MaxAcceleration);
        FlightLog.Info($"{tag} LEG length={profile.Length:0.0} m cap={profile.SpeedCap} abortSpeed={profile.AbortSpeed} " +
                       $"rockStandOff={rockStandOff?.ToString("0") ?? (inRock ? "none (rock ignored)" : "none (rock is an obstacle)")} " +
                       $"plannedAcceleration={planned:0.000} timeLimit={FlightLimits.TimeLimit(profile, planned):0} s");
        FlightLog.Info($"{tag} heading held by gyroscopes, {startTurn:0.00} deg off it at the start");
        FlightLog.Info($"{tag} flight direction in world axes = {Precise(direction)}; mass={mass:0} forward={forward:0} back={back:0}");
        if (!ShipAxes.IsGridAxis(axis))
            FlightLog.Info($"{tag} slanted leg: thrust axis in grid axes = {Precise(axis)} ({ShipAxes.NameOf(axis)})");
        float? minSpeed = ShipAccess.MinSpeed(grid);
        if (minSpeed is > 0)
        {
            float largestPart = Math.Max(Math.Abs(direction.X), Math.Max(Math.Abs(direction.Y), Math.Abs(direction.Z)));
            FlightLog.Info($"{tag} LOAD max mass that can start in this direction at this angle = " +
                           $"{LoadLimits.MaxMass(forward, largestPart, minSpeed.Value):0}");
        }
        return true;
    }

    /// <summary>The ship at one update, as the leg sees it.</summary>
    private readonly record struct Moment(
        FlightSample Sample, Quaternion Orientation, Vector3 Velocity, float SpeedAlong, Vector3 OffLine);

    public StepState Tick(double dt, double motherSpeed)
    {
        if (minerWait.Waiting) return WaitForMiner(dt);
        seconds += dt;
        Moment now = Measure(motherSpeed);
        FlightSample sample = now.Sample;

        Vector3 readBack = input.Check();
        turnRate = Attitude.LocalRate(now.Orientation, heading, FlightLimits.HeadingGain, FlightLimits.TurnMaxRate);
        StopReason limit = LimitPassed(sample);
        if (limit != StopReason.None)
        {
            Log(sample, readBack, force: true, dt);
            return StepState.Fail(limit);
        }

        StepState blocked = WatchAhead(dt, sample.SpeedAlong);
        if (blocked.Failure != StopReason.None) return blocked;

        double remaining = stopAt - Along;
        BrakeWhenThere(remaining, sample);
        if (Braking) return BrakeToStand(sample, readBack, dt);

        if (inRock && !pushing) WatchForStand(sample, dt);
        if (pushing && StartPush(sample, readBack, dt))
            return turnFailed ? StepState.Fail(StopReason.TurnFailed) : StepState.Running;

        StepState thrust = Thrust(now, remaining);
        if (thrust.Failure != StopReason.None) return thrust;
        Slowing = FlightMath.IsBraking(remaining, SpeedCap, planned) && sample.SpeedAlong > FlightLimits.CreepSpeed;
        Log(sample, readBack, force: false, dt);
        return StepState.Running;
    }

    private Moment Measure(double motherSpeed)
    {
        WorldTransform pose = ShipAccess.ShipTransform(grid);
        Vector3 velocity = ShipAccess.Velocity(grid);
        Vector3 offset = WorldMath.Offset(start.Position, pose.Position);
        Along = Vector3.Dot(offset, direction);
        float speedAlong = Vector3.Dot(velocity, direction);
        Vector3 offLine = offset - direction.Times(Along);
        sideSpeed = (velocity - direction * speedAlong).Length();
        FlightSample sample = new(
            Along: Along,
            SpeedAlong: speedAlong,
            Speed: velocity.Length(),
            SideDrift: offLine.Length(),
            RotationDegrees: ShipAccess.AngleDegrees(heading, pose.Orientation),
            MotherSpeed: motherSpeed,
            Seconds: seconds);
        return new Moment(sample, pose.Orientation, velocity, speedAlong, offLine);
    }

    /// <summary>The limit that ends the flight; a contact limit may instead only end the leg.</summary>
    private StopReason LimitPassed(in FlightSample sample)
    {
        UpdateSideLimit(sample);
        StopReason limit = FlightMath.CheckLimits(sample, profile, planned, startTurn, sideLimit);
        if (limit != StopReason.None && !ContactEndsLeg)
            FlightLog.Info($"{tag} LIMIT {limit}: side={sample.SideDrift:0.000} (limit {sideLimit:0.00}) along={sample.Along:0.000} " +
                           $"sideSpeed={sideSpeed:0.000} speed={sample.Speed:0.000} rot={sample.RotationDegrees:0.00} sideInput={lastSideInput}");
        if (!ContactEndsLeg || !FlightMath.IsContactLimit(limit)) return limit;
        if (!Braking)
        {
            LimitHit = limit;
            EndHere($"limit {limit}: side={sample.SideDrift:0.000} (limit {sideLimit:0.00}) rot={sample.RotationDegrees:0.00} " +
                    $"sideSpeed={sideSpeed:0.000} sideInput={lastSideInput}");
        }
        // The other limits still hold.
        return FlightMath.CheckLimits(sample with { SideDrift = 0, RotationDegrees = 0 }, profile, planned);
    }

    /// <summary>
    /// Over the normal side limit the room on the sides is looked at: with room the leg may drift further, and the side
    /// control brings it back, as it is not in contact. Without a <see cref="SideRoom"/> the normal limit holds.
    /// </summary>
    private void UpdateSideLimit(in FlightSample sample)
    {
        if (SideRoom == null || sample.SideDrift <= FlightLimits.MaxSideDrift)
        {
            roomAge = FlightLimits.FreeRoomInterval;
            lastRoomSeconds = sample.Seconds;
            return;
        }
        roomAge += sample.Seconds - lastRoomSeconds;
        lastRoomSeconds = sample.Seconds;
        if (roomAge < FlightLimits.FreeRoomInterval) return;
        roomAge = 0;
        double room = SideRoom();
        sideLimit = FlightMath.SideLimit(room);
        if (freeLogged) return;
        freeLogged = true;
        FlightLog.Info($"{tag} SIDE drift {sample.SideDrift:0.000} m is over {FlightLimits.MaxSideDrift:0.0} m: room on the sides " +
                       $"{(room >= double.MaxValue ? "clear" : $"{room:0.00} m")}, limit now {sideLimit:0.00} m, sideSpeed={sideSpeed:0.000}");
    }

    private StepState WatchAhead(double dt, double speedAlong)
    {
        obstacleAge += dt;
        if (obstacleAge < ObstacleInterval || Braking) return StepState.Running;
        obstacleAge = 0;
        return LookAhead(Math.Max(0, speedAlong));
    }

    /// <summary>Arrived, or too close to brake gently: zero input, the dampeners stop the ship and hold it.</summary>
    private void BrakeWhenThere(double remaining, in FlightSample sample)
    {
        if (Braking || (remaining > FlightLimits.ArriveDistance &&
                        !FlightMath.MustBrakeHard(remaining, sample.SpeedAlong, planned)))
            return;
        Braking = true;
        FlightLog.Info($"{tag} input off: along={Along:0.000} stopAt={stopAt:0.000} speed={sample.Speed:0.000}");
    }

    private StepState BrakeToStand(in FlightSample sample, Vector3 readBack, double dt)
    {
        Slowing = true;
        if (!Write(Vector3.Zero)) return StepState.Fail(StopReason.TurnFailed);
        stillSeconds = sample.Speed <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
        bool stopped = stillSeconds >= HoldSeconds;
        Log(sample, readBack, force: stopped, dt);
        if (!stopped) return StepState.Running;
        input.Write(Vector3.Zero); // ends the turn rate too
        FlightLog.Info($"{tag} leg ended at along={Along:0.000} (stop point {stopAt:0.000}, length {profile.Length:0.000})");
        return StepState.Done;
    }

    /// <summary>The input along the leg and the two inputs that hold the ship on its line.</summary>
    private StepState Thrust(in Moment now, double remaining)
    {
        if (!ShipAccess.TryThrust(grid, axis, out double forward, out double back, out double mass) ||
            !FlightMath.TryInput(FlightMath.Acceleration(remaining, now.Sample.SpeedAlong, SpeedCap, planned),
                mass, forward, back, out float share))
            return StepState.Fail(StopReason.NoThrust);

        (Vector3 sideA, Vector3 sideB) = ShipAxes.SideAxes(axis);
        Vector3 sideVelocity = now.Velocity - direction * now.SpeedAlong;
        if (!TrySideInput(sideA, now.OffLine, sideVelocity, ref sideAEngaged, out float inputA) ||
            !TrySideInput(sideB, now.OffLine, sideVelocity, ref sideBEngaged, out float inputB) ||
            !TryMovement(share, sideA, inputA, sideB, inputB, out Vector3 movement))
            return StepState.Fail(StopReason.NoThrust);
        lastSideInput = $"({inputA:0.000}, {inputB:0.000})";

        return Write(movement)
            ? StepState.Running
            : StepState.Fail(StopReason.TurnFailed);
    }

    /// <summary>
    /// The three inputs as one movement input. On a slanted axis a side input can cancel a part of the travel input:
    /// a ship axis that the flight needs is never left to the dampeners.
    /// </summary>
    private bool TryMovement(float share, Vector3 sideA, float inputA, Vector3 sideB, float inputB, out Vector3 movement)
    {
        movement = Vector3.Zero;
        if (!ShipAccess.TryInputVector(grid, axis, share, out Vector3 travel) ||
            !ShipAccess.TryInputVector(grid, sideA, inputA, out Vector3 first) ||
            !ShipAccess.TryInputVector(grid, sideB, inputB, out Vector3 second))
            return false;
        Vector3 sum = travel + first + second;
        Vector3 even = ShipAxes.IsGridAxis(axis)
            ? sum
            : new Vector3(Held(sum.X, travel.X), Held(sum.Y, travel.Y), Held(sum.Z, travel.Z));
        return ShipAccess.TryGameInput(grid, even, out movement);
    }

    private static float Held(float input, float travel)
    {
        if (travel == 0 || Math.Abs(input) >= FlightLimits.MinInput) return input;
        return MathF.CopySign(FlightLimits.MinInput, travel);
    }

    private StepState LookAhead(double speed)
    {
        double range = FlightMath.BrakingDistance(speed, planned) +
                    (rockStandOff is { } gap ? gap + MiningScenario.RockLookAhead : FlightLimits.ObstacleMargin);
        Sighting seen = obstacles.Find(axis, direction, range);
        loose.Note(tag, seen, Along, announce: profile.SpeedCap > MiningScenario.LoosePassSpeed);

        if (seen.InTheWay is { } hit && !hit.IsRock) return Blocked(hit);
        if (inRock) return StepState.Running;
        if (rockStandOff is not { } standOff)
            return seen.InTheWay is { } rockInTheWay ? Blocked(rockInTheWay) : StepState.Running;

        double? byData = DataRock?.Invoke(range);
        if (GapRules.Nearer(seen.Rock, byData) is not { } rock) return StepState.Running;
        rockAlong = Math.Min(rockAlong ?? double.MaxValue, Along + rock);
        double candidate = Along + rock - standOff;
        // Logged when it moves by 1 m or more, but every closer value counts.
        if (candidate < stopAt - 1)
            FlightLog.Info($"{tag} ROCK at {rock:0.0} m ahead (along={Along:0.0}, rays {seen.Rock?.ToString("0.0") ?? "clear"}, " +
                           $"data {(DataRock == null ? "not used" : byData?.ToString("0.0") ?? "clear")}); stop point now {candidate:0.0} m");
        stopAt = Math.Min(stopAt, candidate);
        return StepState.Running;
    }

    private StepState Blocked(in Obstacle hit)
    {
        // Another miner in the way (M1 and M5 flew to the same waypoint, 11 Dec): wait, then go on. It does not end the flight.
        if (minerWait.TryBegin(tag, hit)) return StepState.Running;
        FlightLog.Info($"{tag} obstacle '{hit.Name}' at {hit.Distance:0.0} m, parts: {hit.Parts}");
        return StepState.Fail(StopReason.Obstacle, FlightText.Obstacle(hit.Name));
    }

    /// <summary>Input off (the dampeners hold the ship) while another miner is ahead; the time does not count for the leg.</summary>
    private StepState WaitForMiner(double dt)
    {
        input.Check();
        // The heading is held while the ship waits: a stale turn rate would let it turn away over a long wait.
        turnRate = Attitude.LocalRate(ShipAccess.ShipTransform(grid).Orientation, heading, FlightLimits.HeadingGain,
            FlightLimits.TurnMaxRate);
        if (!Write(Vector3.Zero)) return StepState.Fail(StopReason.TurnFailed);
        switch (minerWait.Tick(tag, dt, () => obstacles.Find(axis, direction, FlightLimits.ObstacleMargin + 5)))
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

    /// <summary>
    /// Strong thrust until the ship has some speed (<see cref="FlightLimits.StartPushSpeed"/>); true while pushing. All
    /// automatic stops are checked first.
    /// </summary>
    private bool StartPush(in FlightSample sample, Vector3 readBack, double dt)
    {
        if (sample.SpeedAlong >= FlightLimits.StartPushSpeed || pushSeconds >= FlightLimits.StartPushMaxSeconds)
        {
            pushing = false;
            FlightLog.Info($"{tag} start push ended after {pushSteps} steps, {pushSeconds:0.000} s: " +
                           $"speedAlong={sample.SpeedAlong:0.0000} worldVelocity={Precise(ShipAccess.Velocity(grid))}");
            return false;
        }
        pushSeconds += dt;
        pushSteps++;
        turnFailed = !ShipAccess.TryInputVector(grid, axis, FlightLimits.StartPushInput, out Vector3 even) ||
                     !ShipAccess.TryGameInput(grid, even, out Vector3 push) || !Write(push);
        Log(sample, readBack, force: true, dt);
        return true;
    }

    private bool Write(Vector3 movement) => input.WriteMoveAndTurn(movement, turnRate);

    /// <summary>
    /// Normal control is too gentle to start a ship from rest (see <see cref="StartPush"/>), so after rock has stopped
    /// the ship the push is armed again.
    /// </summary>
    private void WatchForStand(in FlightSample sample, double dt)
    {
        standSeconds = sample.SpeedAlong <= FlightLimits.StoppedSpeed ? standSeconds + dt : 0;
        if (standSeconds < FlightLimits.RestartPushWait) return;
        standSeconds = 0;
        pushing = true;
        pushSeconds = 0;
        pushSteps = 0;
        Restarts++;
        FlightLog.Info($"{tag} standing at along={sample.Along:0.000}: start push again (number {Restarts})");
    }

    private bool TrySideInput(Vector3 sideAxis, Vector3 offLine, Vector3 sideVelocity, ref bool engaged, out float share)
    {
        share = 0;
        Vector3 worldAxis = Vector3.Transform(sideAxis, start.Orientation);
        double acceleration = FlightMath.SideAcceleration(Vector3.Dot(offLine, worldAxis), Vector3.Dot(sideVelocity, worldAxis),
            ref engaged);
        if (!engaged) return true;
        return ShipAccess.TryThrust(grid, sideAxis, out double forward, out double back, out double mass) &&
               FlightMath.TryInput(acceleration, mass, forward, back, out share);
    }

    private Vector3 InStartAxes(Vector3 world) => Vector3.Transform(world, Quaternion.Inverse(start.Orientation));

    private static string Precise(Vector3 v) => $"({v.X:0.00000}, {v.Y:0.00000}, {v.Z:0.00000})";

    private void Log(in FlightSample s, Vector3 readBack, bool force, double dt)
    {
        logAge += dt;
        if (!force && logAge < LogInterval) return;
        logAge = 0;
        Vector3 shipVelocity = ShipAccess.Velocity(grid);
        Vector3 shipOffset = WorldMath.Offset(start.Position, ShipAccess.ShipTransform(grid).Position);
        FlightLog.Sample($"{tag} t={s.Seconds:0.00} along={s.Along:0.000} v={s.SpeedAlong:0.000} speed={s.Speed:0.000} " +
                         $"side={s.SideDrift:0.000} rot={s.RotationDegrees:0.00} turn={turnRate} mother={s.MotherSpeed:0.000} " +
                         $"lastWritten={input.LastWritten} readBack={readBack} " +
                         $"offsetInStartShipAxes={Precise(InStartAxes(shipOffset))} velocityInStartShipAxes={Precise(InStartAxes(shipVelocity))} " +
                         $"worldVelocity={Precise(shipVelocity)}");
    }
}
