namespace ClientPlugin.Flight;

/// <summary>
/// On the spot to the docked rotation. After the flight home the ship has it already and this only checks it; after a
/// short way, or a Dock on the way out of the dock, the turn is done here.
/// </summary>
internal sealed class HomeAlignState : IFlightState
{
    private readonly FlightContext context;
    private AlignStep align;

    public HomeAlignState(FlightContext context) => this.context = context;

    public string Status => FlightText.Turning;

    public StatusLight Light => StatusLights.Return;

    public StateOutcome Enter()
    {
        align = new AlignStep(context.Tag, context.Input, context.HomePlace().Orientation);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt) => StateOutcome.From(align.Tick(dt, context.MotherSpeed));
}
