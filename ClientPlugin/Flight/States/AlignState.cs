using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Back at the drill start: turns to its rotation. When another line is wanted, the search for it begins here. Else,
/// from a line beside the first one, the ship moves sideways to the first save point, where the way home begins.
/// </summary>
internal sealed class AlignState : IFlightState
{
    private readonly FlightContext context;
    private AlignStep align;
    private SideLineUp toSavePoint; // for a loaded flight, which has no line book
    private WayToGate toGate;

    public AlignState(FlightContext context) => this.context = context;

    public string Status => FlightText.BackingOut(0, context.Drill.Plan.Length);

    public StatusLight Light => StatusLights.Return;

    public void Resumed()
    {
        toSavePoint?.Resumed();
        toGate?.Resumed();
    }

    public StateOutcome Enter()
    {
        align = new AlignStep(context.Tag, context.Input, context.Drill.Start.Orientation);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        if (toSavePoint != null) return Arrived(toSavePoint.Tick(dt));
        if (toGate != null) return Arrived(toGate.Tick(dt));

        StateOutcome outcome = StateOutcome.From(align.Tick(dt, context.MotherSpeed));
        if (outcome.Signal != FlightSignal.Completed) return outcome;
        DrillRun run = context.Drill;
        WorldTransform pose = ShipAccess.ShipTransform(context.Grid);
        FlightLog.Info($"{context.Tag} RETURNED: {(pose.Position - run.Start.Position).Length():0.000} m and " +
                       $"{ShipAccess.AngleDegrees(pose.Orientation, run.Start.Orientation):0.00} deg from the drill start pose");
        if (NeedsNewLine()) return StateOutcome.Raise(FlightSignal.LineUsedUp);
        // Far off the line without a line beside the first one: a loaded flight that was saved in a sideways move.
        if (!run.IsBesideTheSavePoint && ToSavePoint().Length() <= MiningScenario.SidewaysFrom) return outcome;

        FlightLog.Info($"{context.Tag} NEWLINE back to the save point: {ToSavePoint().Length():0.000} m sideways");
        if (context.Lines == null)
        {
            toSavePoint = context.OntoLine(ToSavePoint, run.Start.Orientation, "NEWLINE back to the save point");
            return Arrived(toSavePoint.Begin());
        }
        context.Lines.Route.Arrived(run.SideShift);
        toGate = new WayToGate(context, run.Start.Orientation);
        return Arrived(toGate.Begin());
    }

    /// <summary>The way to the line through the save point, across the drill line.</summary>
    private Vector3 ToSavePoint()
    {
        Vector3 way = WorldMath.Offset(ShipAccess.ShipTransform(context.Grid).Position, context.Drill.Gate);
        return way - context.Line * Vector3.Dot(way, context.Line);
    }

    private StateOutcome Arrived(StateOutcome outcome)
    {
        if (outcome.Signal == FlightSignal.Completed)
            FlightLog.Info($"{context.Tag} NEWLINE at the save point: {ToSavePoint().Length():0.000} m off its line");
        return outcome;
    }

    /// <summary>
    /// Notes a used-up line. True when another one is to be picked now: with a full cargo that waits for the next trip.
    /// </summary>
    private bool NeedsNewLine()
    {
        DrillRun run = context.Drill;
        if (!run.LineUsedUp || context.Lines == null) return false;
        context.Lines.FinishCurrent();
        return context.CanAddLine && !context.CargoFull && !context.Recalled && run.StuckText == null;
    }
}
