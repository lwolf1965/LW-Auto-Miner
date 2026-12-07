using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The last stretch into the dock, asking to connect near the end. If that does not connect, the game's own connector
/// pull (its parking magnet) is asked after a short wait.
/// </summary>
internal sealed class DockState : IFlightState
{
    private readonly FlightContext context;
    private StraightLeg leg;
    private ProgressWatch progress;
    private double captureSeconds;
    private bool capturing, magnet;

    public DockState(FlightContext context) => this.context = context;

    public string Status => FlightText.Docking;

    public StatusLight Light => StatusLights.Return;

    public void Resumed() => leg?.Resumed();

    /// <summary>The connector pull must not stay on after a docking that is not done.</summary>
    public void Abandon()
    {
        if (!magnet) return;
        context.Magnet(false);
        FlightLog.Info($"{context.Tag} DOCK connector pull switched off. {context.DescribeDocking()}");
    }

    public StateOutcome Enter()
    {
        Vector3 way = WorldMath.Offset(context.PivotNow(), context.HomePlace().Pivot);
        float length = way.Length();
        FlightLog.Info($"{context.Tag} DOCK final stretch {length:0.000} m. {context.DescribeDocking()}");
        if (length <= FlightLimits.ArriveDistance) return BeginCapture();
        // The connector may be beyond the dock point (after a catch that failed): then the stretch goes out.
        Vector3 axis = DockApproach.Axis(way, context.HomePlace().Outward, context.Plan.Axis);
        leg = new StraightLeg(context.Tag, context.Input, context.DockCheck(), axis, way / length,
            MiningScenario.Docking(length), rockStandOff: null);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        if (context.DockedOnMother) return Connected();
        if (capturing) return Capture(dt);

        double left = leg.Length - leg.Along;
        if (left <= MiningScenario.ConnectTryDistance) context.Plan.Connector.RequestConnect();
        if (!leg.Braking && progress.Stalled(leg.Along, dt))
        {
            if (left > MiningScenario.ConnectTryDistance)
                return StateOutcome.Fail(StopReason.DockingFailed);
            leg.EndHere($"no progress for {FlightLimits.NoProgressSeconds:0} s, {left:0.000} m before the dock point");
        }
        StepState step = leg.Tick(dt, context.MotherSpeed);
        return step.Arrived ? BeginCapture() : StateOutcome.From(step);
    }

    private StateOutcome BeginCapture()
    {
        capturing = true;
        context.Input.Write(Vector3.Zero);
        FlightLog.Info($"{context.Tag} DOCK at the dock point, not connected yet. {context.DescribeDocking()}");
        return StateOutcome.Running;
    }

    private StateOutcome Capture(double dt)
    {
        captureSeconds += dt;
        context.Plan.Connector.RequestConnect();
        if (!magnet && captureSeconds >= MiningScenario.MagnetAfter)
        {
            magnet = true;
            bool started = context.Magnet(true);
            FlightLog.Info($"{context.Tag} DOCK asking the game's connector pull: {(started ? "asked" : "the connector has none")}. " +
                           context.DescribeDocking());
        }
        if (captureSeconds < MiningScenario.CaptureSeconds) return StateOutcome.Running;
        FlightLog.Warn($"{context.Tag} DOCK failed. {context.DescribeDocking()}");
        return StateOutcome.Fail(StopReason.DockingFailed);
    }

    private StateOutcome Connected()
    {
        context.Input.Write(Vector3.Zero);
        FlightLog.Info($"{context.Tag} DOCKED{(magnet ? " after asking the connector pull" : "")}. {context.DescribeDocking()}");
        return StateOutcome.Completed;
    }
}
