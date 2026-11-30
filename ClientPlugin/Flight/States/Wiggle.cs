using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One try to shake a wedged ship free: a full push to one side, a full push back, a stop. The gyroscopes only resist
/// turning, so rock may turn the ship. A turn or offset limit ends the pushing, not the flight. No obstacle rays.
/// </summary>
internal sealed class Wiggle
{
    private enum Part { Side, Back, Stop }

    private const double StillSeconds = 1;
    private const double LogInterval = 0.1;

    private readonly FlightContext context;
    private readonly Vector3 push;
    private readonly string name;
    private Vector3 sideWorld;
    private Vector3D startPosition;
    private Quaternion startRotation;
    private double startDepth, partSeconds, stillSeconds, logAge = LogInterval;
    private Part part = Part.Side;

    public Wiggle(FlightContext context, Vector3 push)
    {
        this.context = context;
        this.push = push;
        name = ShipAxes.NearestAxis(push).Name;
    }

    private DrillRun Run => context.Drill;

    public void Begin()
    {
        WorldTransform pose = ShipAccess.ShipTransform(context.Grid);
        startPosition = pose.Position;
        startRotation = pose.Orientation;
        startDepth = Run.Depth;
        sideWorld = Vector3.Transform(push, pose.Orientation);
        FlightLog.Info($"{context.Tag} WIGGLE start: push {name}, then back; depth={startDepth:0.000}, {Run.DescribeDrift()}");
    }

    /// <summary>The ship at one update.</summary>
    private readonly record struct Moment(WorldTransform Pose, Vector3 Velocity, Vector3 ReadBack, double Turned);

    public StateOutcome Tick(double dt)
    {
        partSeconds += dt;
        Moment now = Measure();

        StopReason limit = LimitPassed(now);
        if (limit != StopReason.None) return StateOutcome.Fail(limit);
        EndPushingAtLimit(now.Turned);

        Vector3? input = Push(now.Velocity); // null: the pushing is over
        if (input == null && Stood(now.Velocity, dt)) return Finish(now.Pose);
        Vector3 movement = input ?? Vector3.Zero;
        if (!context.Input.WriteMoveAndTurn(movement, Vector3.Zero)) return StateOutcome.Fail(StopReason.TurnFailed);
        Sample(dt, now, movement);
        return StateOutcome.Running;
    }

    private Moment Measure()
    {
        WorldTransform pose = ShipAccess.ShipTransform(context.Grid);
        return new Moment(pose, ShipAccess.Velocity(context.Grid), context.Input.Check(),
            ShipAccess.AngleDegrees(pose.Orientation, Run.Start.Orientation));
    }

    private StopReason LimitPassed(in Moment now)
    {
        if (!double.IsFinite(now.Velocity.Length() + now.Turned + Run.Depth)) return StopReason.Error;
        if (context.MotherSpeed > FlightLimits.MaxMotherSpeed) return StopReason.MotherMoved;
        return now.Velocity.Length() > MiningScenario.DrillAbortSpeed ? StopReason.TooFast : StopReason.None;
    }

    private void EndPushingAtLimit(double turned)
    {
        if (part == Part.Stop || (turned <= MiningScenario.CircleMaxTurned &&
                                  Run.OffLine <= MiningScenario.CircleMaxOffLine + MiningScenario.LineShiftMax))
            return;
        FlightLog.Info($"{context.Tag} WIGGLE limit: pushing ends, {Run.DescribeDrift()}");
        Next(Part.Stop);
    }

    /// <summary>The input while pushing; null once the push is over and the ship is to stop.</summary>
    private Vector3? Push(Vector3 velocity)
    {
        switch (part)
        {
            case Part.Side:
                if (Vector3.Dot(velocity, sideWorld) < MiningScenario.WiggleSideSpeed &&
                    partSeconds < MiningScenario.WiggleSideSeconds)
                    return push * FlightLimits.StartPushInput;
                Next(Part.Back);
                return Vector3.Zero;
            case Part.Back:
                if (-Vector3.Dot(velocity, context.Line) < MiningScenario.WiggleBackSpeed &&
                    partSeconds < MiningScenario.WiggleBackSeconds)
                    return -context.Plan.Nose * FlightLimits.StartPushInput;
                Next(Part.Stop);
                return Vector3.Zero;
            default:
                return null;
        }
    }

    /// <summary>True when the ship has stood long enough, or the time to stop is up.</summary>
    private bool Stood(Vector3 velocity, double dt)
    {
        stillSeconds = velocity.Length() <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
        return stillSeconds >= StillSeconds || partSeconds >= MiningScenario.WiggleStopSeconds;
    }

    private StateOutcome Finish(WorldTransform pose)
    {
        context.Input.Write(Vector3.Zero);
        Vector3 moved = WorldMath.Offset(startPosition, pose.Position);
        FlightLog.Info($"{context.Tag} WIGGLE end ({name}): went back {startDepth - Run.Depth:0.000} m, " +
                       $"{Vector3.Dot(moved, sideWorld):0.000} m {name}, ship turned " +
                       $"{ShipAccess.AngleDegrees(pose.Orientation, startRotation):0.00} deg, {Run.DescribeDrift()}");
        return StateOutcome.Completed;
    }

    private void Sample(double dt, in Moment now, Vector3 movement)
    {
        logAge += dt;
        if (logAge < LogInterval) return;
        logAge = 0;
        Vector3 local = Vector3.Transform(WorldMath.Offset(startPosition, now.Pose.Position), Quaternion.Inverse(startRotation));
        FlightLog.Sample($"{context.Tag} WIGGLE part={part} t={partSeconds:0.00} depth={Run.Depth:0.000} " +
                         $"speed={now.Velocity.Length():0.000} " +
                         $"turned={now.Turned:0.00} turnSpeed={ShipAccess.AngularVelocity(context.Grid).Length():0.000} " +
                         $"movedInStartShipAxes=({local.X:0.000}, {local.Y:0.000}, {local.Z:0.000}) " +
                         $"lastWritten={movement} readBack={now.ReadBack}");
    }

    private void Next(Part next)
    {
        part = next;
        partSeconds = 0;
    }
}
