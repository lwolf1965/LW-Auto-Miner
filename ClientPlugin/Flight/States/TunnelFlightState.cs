using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// From the save point along the tunnel of the earlier trips, drills off, to a stop before the rock at its end. The
/// drilling of this trip is measured from the save point, so the way back leads there.
/// <para>
/// A line with a <see cref="ResumePoint"/> has two parts: with the rays to before the collected part, then with rock
/// ignored through the narrower tunnel to shortly before the point. Collecting starts there, or earlier where
/// something holds the ship.
/// </para>
/// </summary>
internal sealed class TunnelFlightState : LineTravelState
{
    private ResumePoint resume;
    private bool collected; // the second part, with a resume point

    public TunnelFlightState(FlightContext context) : base(context)
    {
    }

    protected override double PlannedLength => Context.SavePoint.Plan.Length;

    protected override string StallName => "TUNNEL";

    public override StateOutcome Enter()
    {
        bool beside = Context.SavePoint.Side.Length() > MiningScenario.LineUpTolerance;
        if (Context.Recalled && !beside) return StateOutcome.Raise(FlightSignal.Recall); // still at the save point
        Context.BeginDrillAtSavePoint(Context.SavePoint);
        // Beside the save point: the way back moves the ship there before the flight home.
        if (Context.Recalled) return StateOutcome.Raise(FlightSignal.NoRock);
        resume = Context.Lines?.Resume;
        if (resume != null)
            FlightLog.Info($"{Context.Tag} TUNNEL resume: the line stopped at depth={resume.Depth:0.000}, collected " +
                           $"from depth={resume.CollectDepth:0.000}; collect from depth={resume.StartDepth:0.000}");
        double end = resume?.RaysDepth ?? Run.Plan.Length;
        if (!WayAhead(end, out Vector3 direction, out double distance))
            return resume != null ? FlyCollectedPart() : NoMoreRock("the drill line is used up");

        FlightLog.Info($"{Context.Tag} TUNNEL entry from depth={StartDepth:0.000}, " +
            $"up to {distance:0.0} m ahead, {Run.DescribeDrift()}");
        return Fly(new StraightLeg(Context.Tag, Context.Input, Context.DrillPathCheck(), Context.Plan.Nose, direction,
            MiningScenario.TunnelEntry(distance), MiningScenario.RockStandOff, heading: Run.Start.Orientation)
        {
            ContactEndsLeg = true
        });
    }

    protected override StateOutcome Arrived(StraightLeg ended)
    {
        if (collected)
            return CollectFromHere(ended.LimitHit == StopReason.None ? "reached" : $"contact limit {ended.LimitHit}");
        if (ended.LimitHit != StopReason.None)
        {
            FlightLog.Info($"{Context.Tag} TUNNEL contact limit {ended.LimitHit} at depth={Run.Depth:0.000}, " +
                           $"{Run.DescribeDrift()}: drilling from here");
            return StateOutcome.Completed;
        }
        if (resume != null)
        {
            FlightLog.Info($"{Context.Tag} TUNNEL part with the rays over at depth={Run.Depth:0.000}, rock seen " +
                           $"{ended.RockAhead?.ToString("0.0") ?? "none"} m ahead, {Run.DescribeDrift()}");
            return FlyCollectedPart();
        }
        if (ended.RockAhead is not { } rock) return NoMoreRock("no rock seen up to the end of the drill line");
        Context.RockAhead = rock;
        FlightLog.Info($"{Context.Tag} TUNNEL end: depth={Run.Depth:0.000}, " +
            $"rock {rock:0.0} m ahead of the ship, {Run.DescribeDrift()}");
        return StateOutcome.Completed;
    }

    /// <summary>In the collected part, whatever holds the ship is where collecting starts.</summary>
    protected override StateOutcome Stalled() => collected ? CollectFromHere("no progress") : base.Stalled();

    /// <summary>
    /// Through the tunnel that collecting left, which the rays take for rock. The ship has backed out through it
    /// before.
    /// </summary>
    private StateOutcome FlyCollectedPart()
    {
        collected = true;
        Run.ContinueFrom(resume); // from here on, also a way back that begins now is slow in the collected part
        if (!WayAhead(resume.StartDepth, out Vector3 direction, out double distance))
            return CollectFromHere("already there");
        FlightLog.Info($"{Context.Tag} TUNNEL collected part from depth={StartDepth:0.000}: {distance:0.0} m, rock ignored, " +
                       $"{Run.DescribeDrift()}");
        return Fly(Context.InRockLeg(Context.Plan.Nose, direction, MiningScenario.TunnelCollected(distance),
            contactEndsLeg: true));
    }

    private StateOutcome CollectFromHere(string why)
    {
        FlightLog.Info($"{Context.Tag} TUNNEL collected part over ({why}) at depth={Run.Depth:0.000} of " +
                       $"{resume.StartDepth:0.000}, {Run.DescribeDrift()}: collecting from here");
        return StateOutcome.Raise(FlightSignal.AtResumePoint);
    }

    private StateOutcome NoMoreRock(string why) =>
        GiveUpLine($"TUNNEL nothing to drill ({why}) at depth={Run.Depth:0.000}: going back");
}
