using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal sealed class HomeTurnState : IFlightState
{
    private readonly FlightContext context;
    private TurnStep turn;

    public HomeTurnState(FlightContext context) => this.context = context;

    public string Status => FlightText.Turning;

    public StatusLight Light => StatusLights.Return;

    public StateOutcome Enter()
    {
        var target = context.HomePoint();
        var distance = (target - ShipAccess.BoxCentre(context.Grid)).Length();
        if (distance < MiningScenario.HomeSkipDistance) return StateOutcome.Completed;
        FlightLog.Info($"{context.Tag} HOME turn to the point {MiningScenario.Departure.Length:0} m out from the dock, {distance:0.0} m away");
        turn = new TurnStep(context.Tag, context.Input, context.Plan.Nose, target);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt) => StateOutcome.From(turn.Tick(dt, context.MotherSpeed));
}
