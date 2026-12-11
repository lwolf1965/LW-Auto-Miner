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
    private const double ThrusterTimeout = 5;   // s for switched-off thrusters to give thrust after the switch-on
    private const double UndockedSeconds = 2;    // while waiting: not connected this long, someone took the miner

    private readonly FlightContext context;
    private readonly HomeLinkRule link = new();
    private double seconds, looseSeconds, trafficAge, fastest, thrusterSeconds;
    private bool leaving, thrustersWaiting;

    public UndockState(FlightContext context) => this.context = context;

    public string Status => FlightText.Undocking;

    public StatusLight Light => leaving ? StatusLights.Travel : StatusLights.Waiting;

    public StateOutcome Enter()
    {
        context.RedockCause = RedockCause.NotMoving;
        context.ForgetHomeLink();
        ShipAccess.EnsureDampenersOn(context.Grid);
        // A miner may park with its thrusters off: they are switched on here and left on.
        int switched = Ship.Of(context.Miner).Thrusters.SwitchOn(context.Tag);
        thrustersWaiting = switched > 0;
        if (thrustersWaiting) FlightLog.Info($"{context.Tag} UNDOCK switched on {switched} thrusters, waiting for thrust");
        else
        {
            HoldThrust();
            LeaveIfClear();
        }
        return StateOutcome.Running;
    }

    /// <summary>The thrust limits count from here to the dock or the stop (Lone 11 Dec).</summary>
    private void HoldThrust()
    {
        ShipCargo cargo = Ship.Of(context.Miner).Cargo;
        if (cargo.HoldDrive())
            FlightLog.Info($"{context.Tag} CARGO thrust limits held for this trip: weakest {cargo.HeldDrive!.Value.Thrust.Weakest:0} N");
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
        if (thrustersWaiting)
        {
            thrusterSeconds += dt;
            KeepThrustersOn(); // an automation block may switch them off again while the miner is still connected
            if (!Ship.Of(context.Miner).Thrusters.Ready())
            {
                if (thrusterSeconds <= ThrusterTimeout) return StateOutcome.Running;
                FlightLog.Warn($"{context.Tag} UNDOCK thrusters gave no thrust {thrusterSeconds:0.0} s after the switch-on, " +
                               $"POWERCHECK {Ship.Of(context.Miner).Power.DescribeFlight()}");
                return StateOutcome.Fail(StopReason.ThrustersDidNotStart);
            }
            thrustersWaiting = false;
            HoldThrust();
            trafficAge = TrafficInterval; // look at the way at once
            FlightLog.Info($"{context.Tag} UNDOCK thrust is there {thrusterSeconds:0.00} s after the switch-on");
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
        context.Register(); // Dock must work from anywhere later, also if this flight ends in trouble
        context.LogHomeLink(); // as it is in the dock
        context.Plan.Connector.RequestDisconnect();
    }

    /// <summary>
    /// Before the unlock: thrusters that are off are switched on, all of them, so the limits are read with all of them (Lone 11 Dec).
    /// After the unlock a player who switches them off to save fuel is right: the plugin leaves that alone.
    /// </summary>
    private void KeepThrustersOn()
    {
        int switched = Ship.Of(context.Miner).Thrusters.SwitchOn(context.Tag);
        if (switched > 0) FlightLog.Info($"{context.Tag} UNDOCK {switched} thrusters were off again: switched on");
    }

    private StateOutcome Release(double dt)
    {
        seconds += dt;
        HoldThrust(); // a no-op once it is held; after the unlock the thrusters are the player's: not switched on again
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
                           $"POWERCHECK {Ship.Of(context.Miner).Power.DescribeFlight()}");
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
