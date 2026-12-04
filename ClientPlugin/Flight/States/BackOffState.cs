using System;

namespace ClientPlugin.Flight;

/// <summary>
/// The first part of every escape: drills off, off a tight side if there is one, then a short way back (see <see
/// cref="BackWay"/>), also if even that stays blocked. Then the nose circle, or, as the last resort, forward in remove
/// past the stuck spot, ore or not.
/// </summary>
internal sealed class BackOffState : IFlightState
{
    private readonly FlightContext context;
    private BackWay way;

    public BackOffState(FlightContext context) => this.context = context;

    public string Status => FlightText.Drilling(context.Drill.Depth, context.Drill.Plan.Length);

    public StatusLight Light => StatusLights.BackOff;

    public void Resumed() => way?.Resumed();

    public StateOutcome Enter()
    {
        DrillRun run = context.Drill;
        run.Drills.Stop();
        way = new BackWay(context, Math.Max(0, run.BlockedDepth - MiningScenario.BackOff(run.Escapes.StallsHere)), centreFirst: true);
        return Follow(way.Begin());
    }

    public StateOutcome Tick(double dt) => Follow(way.Tick(dt));

    private StateOutcome Follow(StateOutcome outcome) =>
        outcome.Signal is FlightSignal.Completed or FlightSignal.Blocked ? Done() : outcome;

    private StateOutcome Done()
    {
        DrillRun run = context.Drill;
        if (run.Escape == EscapeMethod.NoseCircle) return StateOutcome.Raise(FlightSignal.Circle);
        run.RemoveUntil = run.BlockedDepth + MiningScenario.PastStuck;
        FlightLog.Info($"{context.Tag} ESCAPE {run.Escape}: now at depth={run.Depth:0.000}, removing up to {run.RemoveUntil:0.000}");
        return StateOutcome.Raise(FlightSignal.Resume);
    }
}
