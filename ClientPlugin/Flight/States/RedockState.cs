using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal enum RedockCause { NotMoving, HomeLinkLost, Drifting }

/// <summary>
/// After the disconnect the miner did not move, or moved away by itself, or its home lost the antenna link: it connects
/// again and the flight ends. As in <see cref="DockState"/>,
/// the game's own connector pull is asked after a short wait.
/// </summary>
internal sealed class RedockState : IFlightState
{
    private readonly FlightContext context;
    private double seconds;
    private bool magnet;

    public RedockState(FlightContext context) => this.context = context;

    public string Status => FlightText.Docking;

    public StatusLight Light => StatusLights.Return;

    public StateOutcome Enter()
    {
        context.Input.Write(Vector3.Zero);
        context.LogHolds("REDOCK start");
        return Tick(0);
    }

    public StateOutcome Tick(double dt)
    {
        if (context.DockedOnMother)
        {
            magnet = false; // the connection is made: the pull is left to the game
            context.LogHolds("REDOCK connected");
            return StateOutcome.Fail(Reason(docked: true));
        }
        seconds += dt;
        context.Plan.Connector.RequestConnect();
        if (!magnet && seconds >= MiningScenario.MagnetAfter)
        {
            magnet = true;
            bool started = context.Magnet(true);
            FlightLog.Info($"{context.Tag} REDOCK asking the game's connector pull: {(started ? "asked" : "the connector has none")}. " +
                           context.DescribeDocking());
        }
        if (seconds < MiningScenario.CaptureSeconds) return StateOutcome.Running;
        context.LogHolds("REDOCK failed");
        return StateOutcome.Fail(Reason(docked: false));
    }

    private StopReason Reason(bool docked) => context.RedockCause switch
    {
        RedockCause.HomeLinkLost => docked ? StopReason.HomeNoPowerDocked : StopReason.HomeNoPowerNotDocked,
        RedockCause.Drifting => docked ? StopReason.CannotHoldDocked : StopReason.CannotHoldNotDocked,
        _ => docked ? StopReason.NotMovingDocked : StopReason.NotMovingNotDocked
    };

    /// <summary>The connector pull must not stay on after a docking that is not done.</summary>
    public void Abandon()
    {
        if (!magnet) return;
        magnet = false;
        context.Magnet(false);
        context.LogHolds("REDOCK connector pull switched off");
    }
}
