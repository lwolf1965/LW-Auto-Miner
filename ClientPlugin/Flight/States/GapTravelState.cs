using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Crosses open space on the drill line, drills off: slow until the whole ship is out, then fast, to a stop before the
/// next rock.
/// </summary>
internal sealed class GapTravelState : LineTravelState
{
    public GapTravelState(FlightContext context) : base(context)
    {
    }

    protected override double PlannedLength => Run.Plan.Length;

    protected override string StallName => "GAP travel";

    public override StateOutcome Enter()
    {
        Run.Drills.Stop();
        bool lineLeft = LineLeft(out Vector3 direction, out double distance);
        if (Context.Recalled) return StateOutcome.Raise(FlightSignal.NoRock); // go back
        if (!lineLeft) return NoMoreRock("at the end of the drill line");

        Run.Bodies.Scan(VoxelBodies.Rays);
        RockInPath path = Context.RockInDrillPath();
        RockInPath.Result seen = path.Look(Context.Plan.Nose, direction, Run.Start.Orientation,
            distance + MiningScenario.RockStandOff);
        FlightLog.Info($"{Context.Tag} GAP travel from depth={StartDepth:0.000}, drill line left {distance:0.0} m, " +
                       $"next rock: {seen.Describe()}, asteroid bodies known: {Run.Bodies.Found.Count}");
        if (seen.Open) return NoMoreRock("none seen up to the end of the drill line");

        return Fly(new StraightLeg(Context.Tag, Context.Input, Context.DrillPathCheck(), Context.Plan.Nose, direction,
            MiningScenario.GapTravel(distance), MiningScenario.RockStandOff)
        {
            SlowStart = (MiningScenario.GapSlowDistance, MiningScenario.DrillSpeedCap),
            DataRock = range => path.InData(Context.Plan.Nose, direction, Run.Start.Orientation, range).Distance,
        });
    }

    protected override StateOutcome Arrived(StraightLeg ended)
    {
        if (ended.RockAhead is not { } rock) return NoMoreRock("reached the end of the drill line");
        FlightLog.Info($"{Context.Tag} GAP crossed: depth={Run.Depth:0.000}, " +
            $"rock {rock:0.0} m ahead of the ship, {Run.DescribeDrift()}");
        return StateOutcome.Completed;
    }

    /// <summary>No next-ore search yet: the miner goes back.</summary>
    private StateOutcome NoMoreRock(string why) =>
        GiveUpLine($"GAP no more rock ahead ({why}) at depth={Run.Depth:0.000}: drilling is over, going back");
}
