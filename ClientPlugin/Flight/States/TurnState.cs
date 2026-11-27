using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal sealed class TurnState : IFlightState
{
    private readonly FlightContext context;
    private TurnStep turn;

    public TurnState(FlightContext context) => this.context = context;

    public string Status => FlightText.Turning;

    public StatusLight Light => StatusLights.Travel;

    public StateOutcome Enter()
    {
        turn = new TurnStep(context.Tag, context.Input, context.Plan.Nose, context.Target.Position);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        if (!context.Recalled) return StateOutcome.From(turn.Tick(dt, context.MotherSpeed));
        context.Input.Write(Vector3.Zero); // ends the turn rate too
        return StateOutcome.Raise(FlightSignal.Recall);
    }
}
