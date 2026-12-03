using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Creeps along the drill line while the nose circles, which makes the hole wider than the ship. Also turns the ship
/// straight again and stops it after a limit. The states decide when it ends.
/// </summary>
internal sealed class CircleDrive
{
    private const double LogInterval = 0.25;
    private const double StillSeconds = 1; // how long the ship must stand still to count as stopped

    private readonly FlightContext context;
    private readonly double startDepth;
    private double seconds, circleSeconds, straightenSeconds, haltSeconds, stillSeconds;
    private double logAge = LogInterval, standSeconds, pushSeconds;
    private double reached, reachedThisTurn;
    private bool pushing = true, circling = true;

    public CircleDrive(FlightContext context)
    {
        this.context = context;
        startDepth = context.Drill.Depth;
    }

    private DrillRun Run => context.Drill;

    public int Turns { get; private set; }
    public double TurnsMade => circleSeconds / MiningScenario.CircleTurnSeconds;
    public double CircleSeconds => circleSeconds;
    public double ReachedMost { get; private set; }
    public int Pushes { get; private set; }

    /// <summary>For the log at the end of a circle.</summary>
    public string Describe() =>
        $"turns {TurnsMade:0.00}, largest nose angle reached {ReachedMost:0.0} of {MiningScenario.CircleDegrees:0} deg, " +
        $"pushes {Pushes}";

    public void Resumed() => (pushing, pushSeconds, standSeconds) = (circling, 0, 0);

    /// <summary>Failure: a limit, or the ship cannot be steered.</summary>
    public StateOutcome Circle(double dt)
    {
        circleSeconds += dt;
        double depth = Run.Depth;
        double cone = CircleMath.Cone(circleSeconds, MiningScenario.CircleDegrees * Math.PI / 180, MiningScenario.CircleOpenSeconds);
        double phase = 2 * Math.PI * circleSeconds / MiningScenario.CircleTurnSeconds;
        Quaternion wanted = CircleMath.Wanted(Run.Start.Orientation, context.Plan.Nose, cone, phase);

        StateOutcome step = Steer(dt, "circle", wanted, CircleMath.ForwardSpeed(circleSeconds, MiningScenario.CircleForwardSpeed,
            MiningScenario.CirclePushFactor, MiningScenario.CircleTurnSeconds, MiningScenario.CirclePushSeconds), depth, cone);
        if (step.Failure != StopReason.None) return step;

        ReachedMost = Math.Max(ReachedMost, reached);
        reachedThisTurn = Math.Max(reachedThisTurn, reached);
        if (TurnsMade >= Turns + 1)
        {
            Turns++;
            FlightLog.Info($"{context.Tag} CIRCLE turn {Turns} done: depth={depth:0.000} (gained {depth - startDepth:0.000}), " +
                           $"largest nose angle reached {reachedThisTurn:0.0} deg, cargo {ShipAccess.ReadCargoLoad(context.Miner).CargoMass:0} kg");
            reachedThisTurn = 0;
        }
        return StateOutcome.Running;
    }

    /// <summary>
    /// Straight along the drill line with the drill start rotation, through empty space before the circle begins.
    /// </summary>
    public StateOutcome Reach(double dt, double speed) => Steer(dt, "reach", Run.Start.Orientation, speed, Run.Depth, 0);

    /// <summary>
    /// No forward flight: turns back to the drill start rotation. <paramref name="done"/> when the ship is straight and
    /// stands, or when the time for it is up.
    /// </summary>
    public StateOutcome Straighten(double dt, out bool done)
    {
        done = false;
        circling = pushing = false;
        straightenSeconds += dt;
        StateOutcome step = Steer(dt, "straighten", Run.Start.Orientation, 0, Run.Depth, 0);
        if (step.Failure != StopReason.None) return step;

        double left = ShipAccess.AngleDegrees(ShipAccess.GridTransform(context.Grid).Orientation, Run.Start.Orientation);
        bool straight = left <= MiningScenario.StraightenDegrees &&
                       ShipAccess.Velocity(context.Grid).Length() <= FlightLimits.StoppedSpeed;
        if (!straight && straightenSeconds < MiningScenario.StraightenSeconds) return StateOutcome.Running;

        context.Input.Write(Vector3.Zero);
        done = true;
        FlightLog.Info($"{context.Tag} CIRCLE {(straight ? "straight again" : "NOT straight")}: depth={Run.Depth:0.000}, {Run.DescribeDrift()}");
        return StateOutcome.Running;
    }

    /// <summary>After a limit: no input and no turn. True when the ship stands, or after a time.</summary>
    public bool Halt(double dt)
    {
        circling = pushing = false;
        context.Input.Write(Vector3.Zero);
        haltSeconds += dt;
        stillSeconds = ShipAccess.Velocity(context.Grid).Length() <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
        return stillSeconds >= StillSeconds || haltSeconds >= MiningScenario.StraightenSeconds;
    }

    /// <summary>The ship at one update, as the circle sees it.</summary>
    private readonly record struct Moment(
        WorldTransform Pose, Vector3 Velocity, Vector3 OffLine, double Turned, Vector3 ReadBack);

    private StateOutcome Steer(double dt, string part, Quaternion wanted, double forwardSpeed, double depth, double cone)
    {
        seconds += dt;
        Moment now = Measure();
        StopReason limit = LimitPassed(now, depth);
        if (limit != StopReason.None) return StateOutcome.Fail(limit);

        Vector3 turn = Attitude.LocalRate(now.Pose.Orientation, wanted, MiningScenario.CircleGain, FlightLimits.TurnMaxRate);
        Vector3 movement = Vector3.Zero; // straightening: no input, the dampeners stop and hold the ship
        if (forwardSpeed > 0 && !TryForward(dt, now, forwardSpeed, out movement))
            return StateOutcome.Fail(StopReason.NoThrust);
        if (!context.Input.WriteMoveAndTurn(movement, turn)) return StateOutcome.Fail(StopReason.TurnFailed);

        logAge += dt;
        if (logAge >= LogInterval)
        {
            logAge = 0;
            double mass = ShipAccess.TryThrust(context.Grid, context.Plan.Nose, out _, out _, out double read) ? read : 0;
            FlightLog.Sample($"{context.Tag} CIRCLE t={seconds:0.00} part={part} depth={depth:0.000} " +
                             $"v={Vector3.Dot(now.Velocity, context.Line):0.000} " +
                             $"wantedAngle={cone * 180 / Math.PI:0.0} noseAngle={reached:0.0} " +
                             $"turnError={Attitude.Error(now.Pose.Orientation, wanted).Radians * 180 / Math.PI:0.0} " +
                             $"turned={now.Turned:0.0} " +
                             $"turnSpeed={ShipAccess.AngularVelocity(context.Grid).Length():0.000} " +
                             $"off={now.OffLine.Length():0.000} mass={mass:0} " +
                             $"lastWritten={movement} readBack={now.ReadBack}");
        }
        return StateOutcome.Running;
    }

    private Moment Measure()
    {
        CubeGridComponent grid = context.Grid;
        WorldTransform pose = ShipAccess.ShipTransform(grid);
        Vector3 velocity = ShipAccess.Velocity(grid);
        Vector3 offset = WorldMath.Offset(Run.Origin, pose.Position);
        Vector3 offLine = offset - context.Line * Vector3.Dot(offset, context.Line);
        double turned = ShipAccess.AngleDegrees(pose.Orientation, Run.Start.Orientation);
        reached = CircleMath.DegreesBetween(Vector3.Transform(context.Plan.Nose, pose.Orientation),
            Vector3.Transform(context.Plan.Nose, Run.Start.Orientation));
        return new Moment(pose, velocity, offLine, turned, context.Input.Check());
    }

    private StopReason LimitPassed(in Moment now, double depth)
    {
        if (!double.IsFinite(depth + now.OffLine.Length() + now.Velocity.Length() + now.Turned)) return StopReason.Error;
        if (now.Velocity.Length() > MiningScenario.DrillAbortSpeed) return StopReason.TooFast;
        if (now.OffLine.Length() > MiningScenario.CircleMaxOffLine) return StopReason.OffLine;
        if (now.Turned > MiningScenario.CircleMaxTurned) return StopReason.Rotated;
        return depth < startDepth - MiningScenario.CircleMaxOffLine ? StopReason.WrongWay : StopReason.None;
    }

    /// <summary>The input that creeps along the line; false when there is no thrust for it.</summary>
    private bool TryForward(double dt, in Moment now, double forwardSpeed, out Vector3 movement)
    {
        movement = Vector3.Zero;
        Vector3 line = context.Line;
        Quaternion toShip = Quaternion.Inverse(now.Pose.Orientation);
        WatchForStand(Vector3.Dot(now.Velocity, line), dt);
        if (pushing)
            return ShipAccess.TryGameInput(context.Grid,
                Vector3.Transform(line, toShip) * FlightLimits.StartPushInput, out movement);
        Vector3 acceleration = Vector3.Transform(CircleMath.Acceleration(line, now.OffLine, now.Velocity, forwardSpeed,
            MiningScenario.CircleBackSpeed, MiningScenario.CircleAcceleration), toShip);
        if (!TryAxisInput(new Vector3(1, 0, 0), acceleration.X, out float x) ||
            !TryAxisInput(new Vector3(0, 1, 0), acceleration.Y, out float y) ||
            !TryAxisInput(new Vector3(0, 0, 1), acceleration.Z, out float z))
            return false;
        return ShipAccess.TryGameInput(context.Grid, new Vector3(x, y, z), out movement);
    }

    /// <summary>As on a straight stretch: from a stand only a short strong push gets the ship moving.</summary>
    private void WatchForStand(double speedAlong, double dt)
    {
        if (pushing)
        {
            pushSeconds += dt;
            if (speedAlong >= FlightLimits.StartPushSpeed || pushSeconds >= FlightLimits.StartPushMaxSeconds) pushing = false;
            return;
        }
        standSeconds = speedAlong <= FlightLimits.StoppedSpeed ? standSeconds + dt : 0;
        if (standSeconds < FlightLimits.RestartPushWait) return;
        standSeconds = 0;
        pushSeconds = 0;
        pushing = true;
        Pushes++;
    }

    private bool TryAxisInput(Vector3 shipAxis, double acceleration, out float share)
    {
        share = 0;
        return ShipAccess.TryThrust(context.Grid, shipAxis, out double forward, out double back, out double mass) &&
               FlightMath.TryInput(acceleration, mass, forward, back, out share);
    }
}
