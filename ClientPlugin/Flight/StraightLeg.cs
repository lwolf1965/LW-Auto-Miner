using System;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One straight stretch from where the ship is, along a world direction close to a ship axis, then stop. Without a rock
/// stand-off anything in the way fails it. With one, rock moves the stop point closer. In rock, rock is ignored and the
/// start push is repeated after a stand; other things still fail it.
/// </summary>
internal sealed class StraightLeg
{
    private const double LogInterval = 0.1;
    private const double ObstacleInterval = 0.1;
    private const double HoldSeconds = 1; // how long the ship must stand still to count as stopped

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
    private double? looseUntil;
    private bool playerLogged;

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
        start = ShipAccess.Transform(grid);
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

    private double SpeedCap => GapRules.SpeedCap(profile.SpeedCap, Along, SlowStart?.Distance ?? 0,
        SlowStart?.SpeedCap ?? profile.SpeedCap, looseUntil, MiningScenario.LoosePassSpeed);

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
        if (!ShipAccess.TryThrust(grid, axis, out var forward, out var back, out var mass)) return false;
        planned = FlightMath.PlanAcceleration(mass, forward, back);
        FlightLog.Info($"{tag} LEG length={profile.Length:0.0} m cap={profile.SpeedCap} abortSpeed={profile.AbortSpeed} " +
                       $"rockStandOff={rockStandOff?.ToString("0") ?? (inRock ? "none (rock ignored)" : "none (rock is an obstacle)")} " +
                       $"plannedAcceleration={planned:0.000} timeLimit={FlightLimits.TimeLimit(profile, planned):0} s");
        FlightLog.Info($"{tag} heading held by gyroscopes, {startTurn:0.00} deg off it at the start");
        FlightLog.Info($"{tag} flight direction in world axes = {Precise(direction)}; mass={mass:0} forward={forward:0} back={back:0}");
        var minSpeed = ShipAccess.MinSpeed(grid);
        if (minSpeed is > 0)
        {
            var largestPart = Math.Max(Math.Abs(direction.X), Math.Max(Math.Abs(direction.Y), Math.Abs(direction.Z)));
            FlightLog.Info($"{tag} LOAD max mass that can start in this direction at this angle = " +
                           $"{LoadLimits.MaxMass(forward, largestPart, minSpeed.Value):0}");
        }
        return true;
    }

    public StepState Tick(double dt, double motherSpeed)
    {
        seconds += dt;
        var now = ShipAccess.Transform(grid);
        var velocity = ShipAccess.Velocity(grid);
        var offset = (Vector3)(now.Position - start.Position);
        Along = Vector3.Dot(offset, direction);
        var speedAlong = Vector3.Dot(velocity, direction);
        var offLine = offset - direction * (float)Along;
        var sample = new FlightSample(
            Along: Along,
            SpeedAlong: speedAlong,
            Speed: velocity.Length(),
            SideDrift: offLine.Length(),
            RotationDegrees: ShipAccess.AngleDegrees(heading, now.Orientation),
            MotherSpeed: motherSpeed,
            Seconds: seconds);

        var readBack = input.Check();
        turnRate = Attitude.LocalRate(now.Orientation, heading, FlightLimits.HeadingGain, FlightLimits.TurnMaxRate);
        var limit = FlightMath.CheckLimits(sample, profile, planned, startTurn);
        if (ContactEndsLeg && FlightMath.IsContactLimit(limit))
        {
            if (!Braking)
            {
                LimitHit = limit;
                EndHere($"limit {limit}: side={sample.SideDrift:0.000} rot={sample.RotationDegrees:0.00}");
            }
            // The other limits still hold.
            limit = FlightMath.CheckLimits(sample with { SideDrift = 0, RotationDegrees = 0 }, profile, planned);
        }
        if (limit != StopReason.None)
        {
            Log(sample, readBack, force: true, dt);
            return StepState.Fail(limit);
        }

        obstacleAge += dt;
        if (obstacleAge >= ObstacleInterval && !Braking)
        {
            obstacleAge = 0;
            var blocked = LookAhead(Math.Max(0, sample.SpeedAlong));
            if (blocked.Failure != StopReason.None) return blocked;
        }

        var remaining = stopAt - Along;

        // Arrived, or too close to brake gently: zero input, the dampeners stop the ship and hold it.
        if (!Braking && (remaining <= FlightLimits.ArriveDistance || FlightMath.MustBrakeHard(remaining, sample.SpeedAlong)))
        {
            Braking = true;
            FlightLog.Info($"{tag} input off: along={Along:0.000} stopAt={stopAt:0.000} speed={sample.Speed:0.000}");
        }

        if (Braking)
        {
            Slowing = true;
            if (!Write(Vector3.Zero)) return StepState.Fail(StopReason.TurnFailed);
            stillSeconds = sample.Speed <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
            var stopped = stillSeconds >= HoldSeconds;
            Log(sample, readBack, force: stopped, dt);
            if (!stopped) return StepState.Running;
            input.Write(Vector3.Zero); // ends the turn rate too
            FlightLog.Info($"{tag} leg ended at along={Along:0.000} (stop point {stopAt:0.000}, length {profile.Length:0.000})");
            return StepState.Done;
        }

        if (inRock && !pushing) WatchForStand(sample, dt);
        if (pushing && StartPush(sample, readBack, dt))
            return turnFailed ? StepState.Fail(StopReason.TurnFailed) : StepState.Running;

        if (!ShipAccess.TryThrust(grid, axis, out var forward, out var back, out var mass) ||
            !FlightMath.TryInput(FlightMath.Acceleration(remaining, sample.SpeedAlong, SpeedCap, planned),
                mass, forward, back, out var share))
            return StepState.Fail(StopReason.NoThrust);

        var (sideA, sideB) = ShipAxes.SideAxes(axis);
        var sideVelocity = velocity - direction * (float)speedAlong;
        if (!TrySideInput(sideA, offLine, sideVelocity, ref sideAEngaged, out var inputA) ||
            !TrySideInput(sideB, offLine, sideVelocity, ref sideBEngaged, out var inputB))
            return StepState.Fail(StopReason.NoThrust);

        if (!Write(axis * share + sideA * inputA + sideB * inputB)) return StepState.Fail(StopReason.TurnFailed);
        Slowing = FlightMath.IsBraking(remaining, SpeedCap, planned) && sample.SpeedAlong > FlightLimits.CreepSpeed;
        Log(sample, readBack, force: false, dt);
        return StepState.Running;
    }

    private StepState LookAhead(double speed)
    {
        var range = FlightMath.BrakingDistance(speed, planned) +
                    (rockStandOff is { } gap ? gap + MiningScenario.RockLookAhead : FlightLimits.ObstacleMargin);
        var seen = obstacles.Find(axis, direction, range);
        NotePlayerAndLoose(seen);

        if (seen.InTheWay is { } hit && !hit.IsRock) return Blocked(hit);
        if (inRock) return StepState.Running;
        if (rockStandOff is not { } standOff)
            return seen.InTheWay is { } rockInTheWay ? Blocked(rockInTheWay) : StepState.Running;

        var byData = DataRock?.Invoke(range);
        if (GapRules.Nearer(seen.Rock, byData) is not { } rock) return StepState.Running;
        rockAlong = Math.Min(rockAlong ?? double.MaxValue, Along + rock);
        var candidate = Along + rock - standOff;
        // Logged when it moves by 1 m or more, but every closer value counts.
        if (candidate < stopAt - 1)
            FlightLog.Info($"{tag} ROCK at {rock:0.0} m ahead (along={Along:0.0}, rays {seen.Rock?.ToString("0.0") ?? "clear"}, " +
                           $"data {(DataRock == null ? "not used" : byData?.ToString("0.0") ?? "clear")}); stop point now {candidate:0.0} m");
        stopAt = Math.Min(stopAt, candidate);
        return StepState.Running;
    }

    private StepState Blocked(in Obstacle hit)
    {
        FlightLog.Info($"{tag} obstacle '{hit.Name}' at {hit.Distance:0.0} m, parts: {hit.Parts}");
        return StepState.Fail(StopReason.Obstacle, FlightText.Obstacle(hit.Name));
    }

    private void NotePlayerAndLoose(in Sighting seen)
    {
        if (seen.Player is { } player && !playerLogged)
        {
            playerLogged = true;
            FlightLog.Info($"{tag} PLAYER seen {player:0.0} m ahead: ignored");
        }
        if (seen.Loose is not { } loose) return;
        var until = Along + loose + MiningScenario.LoosePassMargin;
        if (looseUntil is { } known && until <= known) return;
        if ((looseUntil == null || Along >= looseUntil) && profile.SpeedCap > MiningScenario.LoosePassSpeed)
            FlightLog.Info($"{tag} LOOSE item {loose:0.0} m ahead: at most {MiningScenario.LoosePassSpeed:0} m/s past it");
        looseUntil = until;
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
        turnFailed = !Write(axis * FlightLimits.StartPushInput);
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
        var worldAxis = Vector3.Transform(sideAxis, start.Orientation);
        var acceleration = FlightMath.SideAcceleration(Vector3.Dot(offLine, worldAxis), Vector3.Dot(sideVelocity, worldAxis), ref engaged);
        if (!engaged) return true;
        return ShipAccess.TryThrust(grid, sideAxis, out var forward, out var back, out var mass) &&
               FlightMath.TryInput(acceleration, mass, forward, back, out share);
    }

    private Vector3 InStartAxes(Vector3 world) => Vector3.Transform(world, Quaternion.Inverse(start.Orientation));

    private static string Precise(Vector3 v) => $"({v.X:0.00000}, {v.Y:0.00000}, {v.Z:0.00000})";

    private void Log(in FlightSample s, Vector3 readBack, bool force, double dt)
    {
        logAge += dt;
        if (!force && logAge < LogInterval) return;
        logAge = 0;
        var shipVelocity = ShipAccess.Velocity(grid);
        var shipOffset = (Vector3)(ShipAccess.Transform(grid).Position - start.Position);
        FlightLog.Sample($"{tag} t={s.Seconds:0.00} along={s.Along:0.000} v={s.SpeedAlong:0.000} speed={s.Speed:0.000} " +
                         $"side={s.SideDrift:0.000} rot={s.RotationDegrees:0.00} turn={turnRate} mother={s.MotherSpeed:0.000} " +
                         $"lastWritten={input.LastWritten} readBack={readBack} " +
                         $"offsetInStartShipAxes={Precise(InStartAxes(shipOffset))} velocityInStartShipAxes={Precise(InStartAxes(shipVelocity))} " +
                         $"worldVelocity={Precise(shipVelocity)}");
    }
}
