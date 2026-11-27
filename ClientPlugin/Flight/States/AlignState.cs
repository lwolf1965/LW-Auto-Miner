namespace ClientPlugin.Flight;

internal sealed class AlignState : IFlightState
{
    private readonly FlightContext context;
    private AlignStep align;

    public AlignState(FlightContext context) => this.context = context;

    public string Status => FlightText.BackingOut(0, context.Drill.Plan.Length);

    public StatusLight Light => StatusLights.Return;

    public StateOutcome Enter()
    {
        align = new AlignStep(context.Tag, context.Input, context.Drill.Start.Orientation);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        var outcome = StateOutcome.From(align.Tick(dt, context.MotherSpeed));
        if (outcome.Signal != null)
        {
            var pose = ShipAccess.Transform(context.Grid);
            FlightLog.Info($"{context.Tag} RETURNED: {(pose.Position - context.Drill.Start.Position).Length():0.000} m and " +
                           $"{ShipAccess.AngleDegrees(pose.Orientation, context.Drill.Start.Orientation):0.00} deg from the drill start pose");
        }
        return outcome;
    }
}
