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
        var pose = ShipAccess.Transform(context.Grid);
        startPosition = pose.Position;
        startRotation = pose.Orientation;
        startDepth = Run.Depth;
        sideWorld = Vector3.Transform(push, pose.Orientation);
        FlightLog.Info($"{context.Tag} WIGGLE start: push {name}, then back; depth={startDepth:0.000}, {Run.DescribeDrift()}");
    }

    public StateOutcome Tick(double dt)
    {
        partSeconds += dt;
        var grid = context.Grid;
        var pose = ShipAccess.Transform(grid);
        var velocity = ShipAccess.Velocity(grid);
        var readBack = context.Input.Check();
        var turned = ShipAccess.AngleDegrees(pose.Orientation, Run.Start.Orientation);

        if (!double.IsFinite(velocity.Length() + turned + Run.Depth)) return StateOutcome.Fail(StopReason.Error);
        if (context.MotherSpeed > FlightLimits.MaxMotherSpeed) return StateOutcome.Fail(StopReason.MotherMoved);
        if (velocity.Length() > MiningScenario.DrillAbortSpeed) return StateOutcome.Fail(StopReason.TooFast);
        if (part != Part.Stop &&
            (turned > MiningScenario.CircleMaxTurned || Run.OffLine > MiningScenario.CircleMaxOffLine + MiningScenario.LineShiftMax))
        {
            FlightLog.Info($"{context.Tag} WIGGLE limit: pushing ends, {Run.DescribeDrift()}");
            Next(Part.Stop);
        }

        var movement = Vector3.Zero;
        switch (part)
        {
            case Part.Side:
                if (Vector3.Dot(velocity, sideWorld) >= MiningScenario.WiggleSideSpeed || partSeconds >= MiningScenario.WiggleSideSeconds)
                    Next(Part.Back);
                else movement = push * FlightLimits.StartPushInput;
                break;
            case Part.Back:
                if (-Vector3.Dot(velocity, context.Line) >= MiningScenario.WiggleBackSpeed || partSeconds >= MiningScenario.WiggleBackSeconds)
                    Next(Part.Stop);
                else movement = -context.Plan.Nose * FlightLimits.StartPushInput;
                break;
            default:
                stillSeconds = velocity.Length() <= FlightLimits.StoppedSpeed ? stillSeconds + dt : 0;
                if (stillSeconds < StillSeconds && partSeconds < MiningScenario.WiggleStopSeconds) break;
                context.Input.Write(Vector3.Zero);
                var moved = (Vector3)(pose.Position - startPosition);
                FlightLog.Info($"{context.Tag} WIGGLE end ({name}): went back {startDepth - Run.Depth:0.000} m, " +
                               $"{Vector3.Dot(moved, sideWorld):0.000} m {name}, ship turned " +
                               $"{ShipAccess.AngleDegrees(pose.Orientation, startRotation):0.00} deg, {Run.DescribeDrift()}");
                return StateOutcome.Completed;
        }
        if (!context.Input.WriteMoveAndTurn(movement, Vector3.Zero)) return StateOutcome.Fail(StopReason.TurnFailed);

        logAge += dt;
        if (logAge >= LogInterval)
        {
            logAge = 0;
            var local = Vector3.Transform((Vector3)(pose.Position - startPosition), Quaternion.Inverse(startRotation));
            FlightLog.Sample($"{context.Tag} WIGGLE part={part} t={partSeconds:0.00} depth={Run.Depth:0.000} speed={velocity.Length():0.000} " +
                             $"turned={turned:0.00} turnSpeed={ShipAccess.AngularVelocity(grid).Length():0.000} " +
                             $"movedInStartShipAxes=({local.X:0.000}, {local.Y:0.000}, {local.Z:0.000}) lastWritten={movement} readBack={readBack}");
        }
        return StateOutcome.Running;
    }

    private void Next(Part next)
    {
        part = next;
        partSeconds = 0;
    }
}
