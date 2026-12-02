using System;

namespace ClientPlugin.Flight;

/// <summary>
/// Waits in the dock until no other miner is in the way, then lets go. It stays at the connector until the antenna link
/// to its home has held; without it, or if the unlocked miner moves away by itself, back into the dock.
/// </summary>
internal sealed class UndockState : IFlightState
{
    private const double ReleaseTimeout = 3;     // s to get free after the disconnect request
    private const double TrafficInterval = 0.5;
    private const double UndockedSeconds = 2;    // while waiting: not connected this long, someone took the miner

    private readonly FlightContext context;
    private readonly HomeLinkRule link = new();
    private double seconds, looseSeconds, trafficAge, fastest;
    private bool leaving;

    public UndockState(FlightContext context) => this.context = context;

    public string Status => FlightText.Undocking;

    public StatusLight Light => leaving ? StatusLights.Travel : StatusLights.Waiting;

    public StateOutcome Enter()
    {
        context.RedockCause = RedockCause.NotMoving;
        context.ForgetHomeLink();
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
        context.LogHomeLink(); // as it is in the dock
        context.Plan.Connector.RequestDisconnect();
    }

    private StateOutcome Release(double dt)
    {
        seconds += dt;
        bool connected = context.Plan.Connector.IsConnected;
        bool parked = context.Grid.HasActiveParkingBrake;
        if (connected || parked)
        {
            link.Reset();
            return seconds > ReleaseTimeout
                ? StateOutcome.Fail(connected ? StopReason.DisconnectFailed : StopReason.ParkingBrakeOn)
                : StateOutcome.Running;
        }
        // Nothing steers in this wait: the dampeners alone must hold the miner.
        double speed = (ShipAccess.Velocity(context.Grid) - ShipAccess.Velocity(context.Plan.Mother.Grid)).Length();
        fastest = Math.Max(fastest, speed);
        if (DockDriftRule.Drifts(speed))
        {
            FlightLog.Warn($"{context.Tag} UNDOCK cannot hold position: {speed:0.000} m/s against the mother ship " +
                           $"{seconds:0.00} s after the disconnect: back into the dock. " +
                           $"POWERCHECK {FlightPowerReader.Read(context.Miner).Describe()}");
            context.LogHolds("UNDOCK drifting");
            context.RedockCause = RedockCause.Drifting;
            return StateOutcome.Raise(FlightSignal.Drifting);
        }
        bool linked = context.LogHomeLink();
        switch (link.Update(linked, dt))
        {
            case HomeLinkVerdict.Held:
                FlightLog.Info($"{context.Tag} LINK held after the unlock, {seconds:0.0} s after the disconnect: leaving; " +
                               $"fastest in the wait {fastest:0.000} m/s");
                return StateOutcome.Completed;
            case HomeLinkVerdict.Lost:
                FlightLog.Info($"{context.Tag} LINK lost after the unlock: back into the dock");
                context.RedockCause = RedockCause.HomeLinkLost;
                return StateOutcome.Raise(FlightSignal.NoHomeLink);
            default:
                return StateOutcome.Running;
        }
    }
}
