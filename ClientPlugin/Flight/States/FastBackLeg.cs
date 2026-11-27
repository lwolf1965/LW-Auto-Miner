namespace ClientPlugin.Flight;

/// <summary>
/// The fast stretch back to depth 0. Blocked (a limit or no progress) means: go on slowly. The rays are only logged.
/// </summary>
internal sealed class FastBackLeg
{
    private const double ArrivedDistance = 0.2;

    private readonly FlightContext context;
    private StraightLeg leg;
    private ProgressWatch progress;
    private double rayAge = MiningScenario.FastRayInterval;
    private string ended;

    public FastBackLeg(FlightContext context) => this.context = context;

    public string Why => ended;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Begin()
    {
        var (direction, distance) = context.Drill.WayTo(0);
        if (distance < ArrivedDistance) return StateOutcome.Completed;
        FlightLog.Info($"{context.Tag} RETURN: fast from depth={context.Drill.Depth:0.000}, at most " +
                       $"{MiningScenario.FastBackSpeedCap:0.0} m/s");
        leg = context.InRockLeg(-context.Plan.Nose, direction, MiningScenario.FastBack(distance), contactEndsLeg: true);
        if (!leg.TryBegin()) return StateOutcome.Fail(StopReason.NoThrust);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        rayAge += dt;
        if (!leg.Braking && rayAge >= MiningScenario.FastRayInterval)
        {
            rayAge = 0;
            StuckScan.LogFlightRays(context);
        }
        if (!leg.Braking && progress.Stalled(leg.Along, dt))
        {
            ended = $"no progress for {FlightLimits.NoProgressSeconds:0} s on the fast way back";
            leg.EndHere($"the way back is blocked after {leg.Along:0.000} m");
        }
        var step = leg.Tick(dt, context.MotherSpeed);
        if (leg.LimitHit != StopReason.None) ended ??= $"limit {leg.LimitHit} on the fast way back, {context.Drill.DescribeDrift()}";
        if (!step.Arrived) return StateOutcome.From(step);
        return ended == null || context.Drill.Depth <= ArrivedDistance
            ? StateOutcome.Completed
            : StateOutcome.Raise(FlightSignal.Blocked);
    }
}
