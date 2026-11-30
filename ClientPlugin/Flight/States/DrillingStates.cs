namespace ClientPlugin.Flight;

/// <summary>Through rock with the bigger cut, keeping nothing.</summary>
internal sealed class DrillRemoveState : IFlightState
{
    private readonly FlightContext context;
    private DrillStretch stretch;

    public DrillRemoveState(FlightContext context) => this.context = context;

    public StatusLight Light => StatusLights.Remove;

    public string Status => FlightText.Drilling(stretch?.Depth ?? context.Drill?.Depth ?? 0, context.Drill?.Plan.Length ?? 0);

    public void Resumed() => stretch?.Resumed();

    public StateOutcome Enter()
    {
        stretch = new DrillStretch(context);
        StateOutcome begun = stretch.Begin();
        if (begun.Failure != StopReason.None || begun.Signal != null) return begun;
        if (stretch.OreFound) return StateOutcome.Raise(FlightSignal.OreAhead);

        FlightLog.Info($"{context.Tag} DRILL mode Remove at depth={stretch.Depth:0.000}, " +
                       $"speed={ShipAccess.Velocity(context.Grid).Length():0.000}: {stretch.Why}");
        return context.Drill.Drills.TryStart(DrillMode.Remove) ? StateOutcome.Running : StateOutcome.Fail(StopReason.Error);
    }

    public StateOutcome Tick(double dt)
    {
        StateOutcome outcome = stretch.Tick(dt);
        if (outcome.Failure != StopReason.None || outcome.Signal != null) return outcome;
        return !stretch.Braking && stretch.OreFound ? StateOutcome.Raise(FlightSignal.OreAhead) : StateOutcome.Running;
    }
}
