using System;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Flies one straight stretch from where the ship is now, along a world direction close to one ship axis, then stops.
/// Without a rock stand-off, anything in the way fails the leg. With one, rock moves the stop point closer and
/// anything else still fails the leg. All game input goes through <see cref="ShipInput"/>.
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
    private readonly WorldTransform start;

    private double stopAt;
    private double planned;
    private double seconds, stillSeconds, logAge, obstacleAge = ObstacleInterval; // check before the first thrust
    private bool pushing = true, sideAEngaged, sideBEngaged;
    private double pushSeconds;
    private int pushSteps;

    public StraightLeg(string tag, ShipInput input, ObstacleCheck obstacles, Vector3 axis, Vector3 direction,
        LegProfile profile, double? rockStandOff)
    {
        this.tag = tag;
        this.input = input;
        grid = input.Grid;
        this.obstacles = obstacles;
        this.axis = axis;
        this.direction = direction;
        this.profile = profile;
        this.rockStandOff = rockStandOff;
        start = ShipAccess.Transform(grid);
        stopAt = profile.Length;
    }

    public double Length => profile.Length;
    public double Along { get; private set; }
    public bool Braking { get; private set; }

    /// <summary>True while the ship slows down, on the braking curve or with the input off.</summary>
    public bool Slowing { get; private set; }

    /// <summary>Reads mass and thrust and logs the plan. False when there is no thrust along the leg.</summary>
    public bool TryBegin()
    {
        if (!ShipAccess.TryThrust(grid, axis, out var forward, out var back, out var mass)) return false;
        planned = FlightMath.PlanAcceleration(mass, forward, back);
        FlightLog.Info($"{tag} LEG length={profile.Length:0.0} m cap={profile.SpeedCap} abortSpeed={profile.AbortSpeed} " +
                       $"rockStandOff={rockStandOff?.ToString("0") ?? "none (rock is an obstacle)"} " +
                       $"plannedAcceleration={planned:0.000} timeLimit={FlightLimits.TimeLimit(profile, planned):0} s");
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
            RotationDegrees: ShipAccess.AngleDegrees(start.Orientation, now.Orientation),
            MotherSpeed: motherSpeed,
            Seconds: seconds);

        var readBack = input.Check();
        var limit = FlightMath.CheckLimits(sample, profile, planned);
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
            input.Write(Vector3.Zero);
            stillSeconds = sample.Speed <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
            var stopped = stillSeconds >= HoldSeconds;
            Log(sample, readBack, force: stopped, dt);
            if (!stopped) return StepState.Running;
            FlightLog.Info($"{tag} leg ended at along={Along:0.000} (stop point {stopAt:0.000}, length {profile.Length:0.000})");
            return StepState.Done;
        }

        if (pushing && StartPush(sample, readBack, dt)) return StepState.Running;

        if (!ShipAccess.TryThrust(grid, axis, out var forward, out var back, out var mass) ||
            !FlightMath.TryInput(FlightMath.Acceleration(remaining, sample.SpeedAlong, profile.SpeedCap, planned),
                mass, forward, back, out var share))
            return StepState.Fail(StopReason.NoThrust);

        var (sideA, sideB) = ShipAxes.SideAxes(axis);
        var sideVelocity = velocity - direction * (float)speedAlong;
        if (!TrySideInput(sideA, offLine, sideVelocity, ref sideAEngaged, out var inputA) ||
            !TrySideInput(sideB, offLine, sideVelocity, ref sideBEngaged, out var inputB))
            return StepState.Fail(StopReason.NoThrust);

        input.Write(axis * share + sideA * inputA + sideB * inputB);
        Slowing = FlightMath.IsBraking(remaining, profile.SpeedCap, planned) && sample.SpeedAlong > FlightLimits.CreepSpeed;
        Log(sample, readBack, force: false, dt);
        return StepState.Running;
    }

    private StepState LookAhead(double speed)
    {
        var range = FlightMath.BrakingDistance(speed, planned) +
                    (rockStandOff is { } gap ? gap + MiningScenario.RockLookAhead : FlightLimits.ObstacleMargin);
        if (obstacles.Find(axis, direction, range) is not { } hit) return StepState.Running;

        if (rockStandOff is not { } standOff || !hit.IsRock)
        {
            FlightLog.Info($"{tag} obstacle '{hit.Name}' at {hit.Distance:0.0} m");
            return StepState.Fail(StopReason.Obstacle, $"obstacle - {hit.Name}"); // status format from Lone
        }

        var candidate = Along + hit.Distance - standOff;
        // Logged when it moves by 1 m or more, but every closer value counts.
        if (candidate < stopAt - 1)
            FlightLog.Info($"{tag} ROCK at {hit.Distance:0.0} m ahead (along={Along:0.0}); stop point now {candidate:0.0} m");
        stopAt = Math.Min(stopAt, candidate);
        return StepState.Running;
    }

    /// <summary>
    /// Strong thrust on the flight axis until the ship has some speed (see <see cref="FlightLimits.StartPushSpeed"/>).
    /// Returns true while pushing. All the automatic stops are checked before this on every step.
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
        input.Write(axis * FlightLimits.StartPushInput);
        Log(sample, readBack, force: true, dt);
        return true;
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
                         $"side={s.SideDrift:0.000} rot={s.RotationDegrees:0.00} mother={s.MotherSpeed:0.000} " +
                         $"lastWritten={input.LastWritten} readBack={readBack} " +
                         $"offsetInStartShipAxes={Precise(InStartAxes(shipOffset))} velocityInStartShipAxes={Precise(InStartAxes(shipVelocity))} " +
                         $"worldVelocity={Precise(shipVelocity)}");
    }
}
