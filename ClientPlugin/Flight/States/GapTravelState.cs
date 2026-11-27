namespace ClientPlugin.Flight;

/// <summary>
/// Crosses open space on the drill line, drills off: slow until the whole ship is out, then fast, to a stop before the
/// next rock.
/// </summary>
internal sealed class GapTravelState : IFlightState
{
    private const double ArrivedDistance = 0.2;

    private readonly FlightContext context;
    private StraightLeg leg;
    private ProgressWatch progress;
    private double startDepth;
    private readonly BodyRescan bodySearch = new();

    public GapTravelState(FlightContext context) => this.context = context;

    private DrillRun Run => context.Drill;

    public string Status => leg is { Slowing: true } ? FlightText.Braking
        : FlightText.Travelling(startDepth + (leg?.Along ?? 0), Run.Plan.Length);

    public StatusLight Light => StatusLights.Travel;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter()
    {
        Run.Drills.Stop();
        startDepth = Run.Depth;
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.NoRock); // go back
        var (direction, distance) = Run.WayTo(Run.Plan.Length);
        if (distance < ArrivedDistance || startDepth >= Run.Plan.Length) return NoMoreRock("at the end of the drill line");

        Run.Bodies.Scan(VoxelBodies.Rays);
        var path = context.RockInDrillPath();
        var seen = path.Look(context.Plan.Nose, direction, Run.Start.Orientation, distance + MiningScenario.RockStandOff);
        FlightLog.Info($"{context.Tag} GAP travel from depth={startDepth:0.000}, drill line left {distance:0.0} m, " +
                       $"next rock: {seen.Describe()}, asteroid bodies known: {Run.Bodies.Found.Count}");
        if (seen.Open) return NoMoreRock("none seen up to the end of the drill line");

        leg = new StraightLeg(context.Tag, context.Input, context.DrillPathCheck(), context.Plan.Nose, direction,
            MiningScenario.GapTravel(distance), MiningScenario.RockStandOff)
        {
            SlowStart = (MiningScenario.GapSlowDistance, MiningScenario.DrillSpeedCap),
            DataRock = range => path.InData(context.Plan.Nose, direction, Run.Start.Orientation, range).Distance,
        };
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        bodySearch.Tick(Run.Bodies, dt, allowed: !leg.Braking);
        if (!leg.Braking && progress.Stalled(leg.Along, dt))
        {
            // Something the checks did not see holds the ship: the same way out as in drilling.
            Run.BlockedDepth = Run.Depth;
            Run.BlockedInOre = false;
            FlightLog.Warn($"{context.Tag} GAP travel stalled at depth={Run.Depth:0.000}: no progress for " +
                           $"{FlightLimits.NoProgressSeconds:0} s");
            return StateOutcome.Raise(FlightSignal.Blocked);
        }
        if (context.Recalled) leg.EndHere("stop button");
        var step = leg.Tick(dt, context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.NoRock);

        if (leg.RockAhead is not { } rock) return NoMoreRock("reached the end of the drill line");
        FlightLog.Info($"{context.Tag} GAP crossed: depth={Run.Depth:0.000}, rock {rock:0.0} m ahead of the ship, {Run.DescribeDrift()}");
        return StateOutcome.Completed;
    }

    /// <summary>No next-ore search yet: the miner goes back.</summary>
    private StateOutcome NoMoreRock(string why)
    {
        FlightLog.Info($"{context.Tag} GAP no more rock ahead ({why}) at depth={Run.Depth:0.000}: drilling is over, going back");
        return StateOutcome.Raise(FlightSignal.NoRock);
    }
}
