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

    public void Resumed() => (pushing, pushSeconds, standSeconds) = (circling, 0, 0);

    /// <summary>Failure: a limit, or the ship cannot be steered.</summary>
    public StateOutcome Circle(double dt)
    {
        circleSeconds += dt;
        var depth = Run.Depth;
        var cone = CircleMath.Cone(circleSeconds, MiningScenario.CircleDegrees * Math.PI / 180, MiningScenario.CircleOpenSeconds);
        var phase = 2 * Math.PI * circleSeconds / MiningScenario.CircleTurnSeconds;
        var wanted = CircleMath.Wanted(Run.Start.Orientation, context.Plan.Nose, cone, phase);

        var step = Steer(dt, "circle", wanted, MiningScenario.CircleForwardSpeed, depth, cone);
        if (step.Failure != StopReason.None) return step;

        ReachedMost = Math.Max(ReachedMost, reached);
        reachedThisTurn = Math.Max(reachedThisTurn, reached);
        if ((int)TurnsMade > Turns)
        {
            Turns++;
            FlightLog.Info($"{context.Tag} CIRCLE turn {Turns} done: depth={depth:0.000} (gained {depth - startDepth:0.000}), " +
                           $"largest nose angle reached {reachedThisTurn:0.0} deg, cargo {ShipAccess.ReadCargoLoad(context.Miner).CargoMass:0} kg");
            reachedThisTurn = 0;
        }
        return StateOutcome.Running;
    }

    /// <summary>
    /// No forward flight: turns back to the drill start rotation. <paramref name="done"/> when the ship is straight and
    /// stands, or when the time for it is up.
    /// </summary>
    public StateOutcome Straighten(double dt, out bool done)
    {
        done = false;
        circling = pushing = false;
        straightenSeconds += dt;
        var step = Steer(dt, "straighten", Run.Start.Orientation, 0, Run.Depth, 0);
        if (step.Failure != StopReason.None) return step;

        var left = ShipAccess.AngleDegrees(ShipAccess.Transform(context.Grid).Orientation, Run.Start.Orientation);
        var straight = left <= MiningScenario.StraightenDegrees &&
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

    private StateOutcome Steer(double dt, string part, Quaternion wanted, double forwardSpeed, double depth, double cone)
    {
        seconds += dt;
        var grid = context.Grid;
        var pose = ShipAccess.Transform(grid);
        var velocity = ShipAccess.Velocity(grid);
        var line = context.Line;
        var offset = (Vector3)(pose.Position - Run.Origin);
        var offLine = offset - line * Vector3.Dot(offset, line);
        var turned = ShipAccess.AngleDegrees(pose.Orientation, Run.Start.Orientation);
        reached = CircleMath.DegreesBetween(Vector3.Transform(context.Plan.Nose, pose.Orientation),
            Vector3.Transform(context.Plan.Nose, Run.Start.Orientation));
        var readBack = context.Input.Check();

        if (!double.IsFinite(depth + offLine.Length() + velocity.Length() + turned)) return StateOutcome.Fail(StopReason.Error);
        if (velocity.Length() > MiningScenario.DrillAbortSpeed) return StateOutcome.Fail(StopReason.TooFast);
        if (offLine.Length() > MiningScenario.CircleMaxOffLine) return StateOutcome.Fail(StopReason.OffLine);
        if (turned > MiningScenario.CircleMaxTurned) return StateOutcome.Fail(StopReason.Rotated);
        if (depth < startDepth - MiningScenario.CircleMaxOffLine) return StateOutcome.Fail(StopReason.WrongWay);

        var turn = Attitude.LocalRate(pose.Orientation, wanted, MiningScenario.CircleGain, FlightLimits.TurnMaxRate);
        var toShip = Quaternion.Inverse(pose.Orientation);

        var movement = Vector3.Zero; // straightening: no input, the dampeners stop and hold the ship
        if (forwardSpeed > 0)
        {
            WatchForStand(Vector3.Dot(velocity, line), dt);
            if (pushing) movement = Vector3.Transform(line, toShip) * FlightLimits.StartPushInput;
            else
            {
                var acceleration = Vector3.Transform(CircleMath.Acceleration(line, offLine, velocity, forwardSpeed,
                    MiningScenario.CircleBackSpeed, MiningScenario.CircleAcceleration), toShip);
                if (!TryAxisInput(new Vector3(1, 0, 0), acceleration.X, out var x) ||
                    !TryAxisInput(new Vector3(0, 1, 0), acceleration.Y, out var y) ||
                    !TryAxisInput(new Vector3(0, 0, 1), acceleration.Z, out var z))
                    return StateOutcome.Fail(StopReason.NoThrust);
                movement = new Vector3(x, y, z);
            }
        }
        if (!context.Input.WriteMoveAndTurn(movement, turn)) return StateOutcome.Fail(StopReason.TurnFailed);

        logAge += dt;
        if (logAge >= LogInterval)
        {
            logAge = 0;
            var mass = ShipAccess.TryThrust(grid, context.Plan.Nose, out _, out _, out var now) ? now : 0;
            FlightLog.Sample($"{context.Tag} CIRCLE t={seconds:0.00} part={part} depth={depth:0.000} v={Vector3.Dot(velocity, line):0.000} " +
                             $"wantedAngle={cone * 180 / Math.PI:0.0} noseAngle={reached:0.0} " +
                             $"turnError={Attitude.Error(pose.Orientation, wanted).Radians * 180 / Math.PI:0.0} turned={turned:0.0} " +
                             $"turnSpeed={ShipAccess.AngularVelocity(grid).Length():0.000} off={offLine.Length():0.000} mass={mass:0} " +
                             $"lastWritten={movement} readBack={readBack}");
        }
        return StateOutcome.Running;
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
        return ShipAccess.TryThrust(context.Grid, shipAxis, out var forward, out var back, out var mass) &&
               FlightMath.TryInput(acceleration, mass, forward, back, out share);
    }
}
