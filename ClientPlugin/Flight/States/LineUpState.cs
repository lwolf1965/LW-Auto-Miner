namespace ClientPlugin.Flight;

/// <summary>
/// A turn on the spot can move the ship a metre or two. This moves the connector back onto the dock line.
/// </summary>
internal sealed class LineUpState : IFlightState
{
    private readonly SideLineUp lineUp;

    public LineUpState(FlightContext context) =>
        // Leaving and reaching the dock, the mother ship is not an obstacle.
        lineUp = new SideLineUp(context, context.Plan.Axis,
            () => DockPose.Across(context.PivotNow(), context.HomePlace()),
            (axis, direction, distance) => new StraightLeg(context.Tag, context.Input, context.DockCheck(), axis,
                direction, MiningScenario.LineUp(distance), rockStandOff: null),
            "DOCK line-up");

    public string Status => FlightText.Docking;

    public StatusLight Light => StatusLights.Return;

    public void Resumed() => lineUp.Resumed();

    public StateOutcome Enter() => lineUp.Begin();

    public StateOutcome Tick(double dt) => lineUp.Tick(dt);
}
