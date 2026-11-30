using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// At the save point of a later trip: turns to the saved rotation, roll included, then moves sideways onto the saved
/// drill line, so that the ship fits its tunnel again. With another line to pick first, onto the first line.
/// </summary>
internal sealed class SavePointAlignState : IFlightState
{
    private readonly FlightContext context;
    private AlignStep align;
    private SideLineUp lineUp;
    private SavePoint target;
    private bool goingBack;

    public SavePointAlignState(FlightContext context) => this.context = context;

    private SavePoint Point => context.SavePoint;

    public string Status => lineUp == null ? FlightText.Turning : FlightText.Travelling(0, Point.Plan.Length);

    public StatusLight Light => StatusLights.Travel;

    public void Resumed() => lineUp?.Resumed();

    public StateOutcome Enter()
    {
        align = new AlignStep(context.Tag, context.Input, Point.Start.Orientation);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        if (context.Recalled && !goingBack)
        {
            context.Input.Write(Vector3.Zero); // ends the turn rate too
            if (lineUp == null || target.Side.Length() <= MiningScenario.LineUpTolerance)
                return StateOutcome.Raise(FlightSignal.Recall);
            goingBack = true; // on the way to a line beside the save point: back there first
            return LineUpTo(context.Lines.First);
        }
        if (lineUp != null) return Logged(lineUp.Tick(dt));

        StepState step = align.Tick(dt, context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);
        // The last trip used this line up with a full cargo: a new one is picked first, from the first save point.
        return LineUpTo(NeedsNewLine ? context.Lines.First : Point);
    }

    private bool NeedsNewLine => context.Lines is { CurrentDone: true } && context.CanAddLine;

    private StateOutcome LineUpTo(SavePoint point)
    {
        target = point;
        lineUp = context.OntoLine(() => point.Across(ShipAccess.ShipTransform(context.Grid).Position),
            Point.Start.Orientation, "SAVEPOINT line-up");
        return Logged(lineUp.Begin());
    }

    private StateOutcome Logged(StateOutcome outcome)
    {
        if (outcome.Signal != FlightSignal.Completed) return outcome;
        StateOutcome next = goingBack ? StateOutcome.Raise(FlightSignal.Recall)
            : NeedsNewLine ? StateOutcome.Raise(FlightSignal.LineUsedUp)
            : outcome;
        WorldTransform pose = ShipAccess.ShipTransform(context.Grid);
        FlightLog.Info($"{context.Tag} SAVEPOINT reached: {target.Across(pose.Position).Length():0.000} m off the line, " +
                       $"{(pose.Position - target.Start.Position).Length():0.000} m from the point, " +
                       $"{ShipAccess.AngleDegrees(pose.Orientation, target.Start.Orientation):0.00} deg from its rotation");
        return next;
    }
}
