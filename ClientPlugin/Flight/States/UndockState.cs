namespace ClientPlugin.Flight;

/// <summary>Waits in the dock until no other miner is in the way, then lets go.</summary>
internal sealed class UndockState : IFlightState
{
    private const double ReleaseTimeout = 3;     // s to get free after the disconnect request
    private const double SettleSeconds = 1;
    private const double TrafficInterval = 0.5;
    private const double UndockedSeconds = 2;    // while waiting: not connected this long, someone took the miner

    private readonly FlightContext context;
    private double seconds, freeSeconds, looseSeconds, trafficAge;
    private bool leaving;

    public UndockState(FlightContext context) => this.context = context;

    public string Status => FlightText.Undocking;

    public StatusLight Light => leaving ? StatusLights.Travel : StatusLights.Waiting;

    public StateOutcome Enter()
    {
        ShipAccess.EnsureDampenersOn(context.Grid);
        LeaveIfClear();
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt) => leaving ? Release(dt) : Wait(dt);

    private StateOutcome Wait(double dt)
    {
        looseSeconds = context.DockedOnMother ? 0 : looseSeconds + dt;
        context.TakenFromDock = looseSeconds >= UndockedSeconds;
        if (context.Recalled || context.TakenFromDock)
        {
            context.StopWaiting();
            return StateOutcome.Raise(FlightSignal.Recall);
        }
        trafficAge += dt;
        if (trafficAge >= TrafficInterval && looseSeconds == 0) LeaveIfClear();
        return StateOutcome.Running;
    }

    private void LeaveIfClear()
    {
        trafficAge = 0;
        if (!context.WayIsClear(context.Routes.Outbound(departing: true))) return;
        context.StopWaiting();
        leaving = true;
        // The dock as it is now: the mother ship may have moved while the miner waited.
        context.RememberHome();
        context.Plan.Connector.RequestDisconnect();
    }

    private StateOutcome Release(double dt)
    {
        seconds += dt;
        bool connected = context.Plan.Connector.IsConnected;
        bool parked = context.Grid.HasActiveParkingBrake;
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
