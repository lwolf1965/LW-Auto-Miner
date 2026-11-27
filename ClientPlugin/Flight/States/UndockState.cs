namespace ClientPlugin.Flight;

internal sealed class UndockState : IFlightState
{
    private const double ReleaseTimeout = 3;     // s to get free after the disconnect request
    private const double SettleSeconds = 1;

    private readonly FlightContext context;
    private double seconds, freeSeconds;

    public UndockState(FlightContext context) => this.context = context;

    public string Status => FlightText.Undocking;

    public StatusLight Light => StatusLights.Travel;

    public StateOutcome Enter()
    {
        context.RememberHome();
        ShipAccess.EnsureDampenersOn(context.Grid);
        context.Plan.Connector.RequestDisconnect();
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        seconds += dt;
        var connected = context.Plan.Connector.IsConnected;
        var parked = context.Grid.HasActiveParkingBrake;
        if (connected || parked)
        {
            freeSeconds = 0;
            return seconds > ReleaseTimeout
                ? StateOutcome.Fail(connected ? StopReason.DisconnectFailed : StopReason.ParkingBrakeOn)
                : StateOutcome.Running;
        }
        freeSeconds += dt;
        return freeSeconds < SettleSeconds ? StateOutcome.Running : StateOutcome.Completed;
    }
}
