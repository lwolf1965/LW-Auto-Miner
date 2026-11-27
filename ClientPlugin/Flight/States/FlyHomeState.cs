using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Nose first to the point straight out from the dock. Anything in the way, rock too, stops the flight.</summary>
internal sealed class FlyHomeState : IFlightState
{
    private readonly FlightContext context;
    private StraightLeg leg;
    private double length;

    public FlyHomeState(FlightContext context) => this.context = context;

    public string Status => FlightText.Returning(leg?.Along ?? 0, length);

    public StatusLight Light => StatusLights.Return;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter()
    {
        var way = (Vector3)(context.HomePoint() - ShipAccess.BoxCentre(context.Grid));
        length = way.Length();
        if (length < MiningScenario.HomeSkipDistance) return StateOutcome.Completed;
        leg = new StraightLeg(context.Tag, context.Input,
            new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }), context.Plan.Nose,
            way / (float)length, MiningScenario.Approach(length), rockStandOff: null);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt) => StateOutcome.From(leg.Tick(dt, context.MotherSpeed));
}
