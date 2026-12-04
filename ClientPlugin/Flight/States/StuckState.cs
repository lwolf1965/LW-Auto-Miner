namespace ClientPlugin.Flight;

/// <summary>
/// In the order they are tried; each starts with backing off. Going back is what is left when all are used up.
/// </summary>
internal enum EscapeMethod { NoseCircle, BackOffAndRemove }

/// <summary>Only decides, as the <see cref="EscapePolicy"/> says: the next escape, or giving up.</summary>
internal sealed class StuckState : IFlightState
{
    private readonly FlightContext context;

    public StuckState(FlightContext context) => this.context = context;

    /// <summary>No text of its own: it shows the drill depth.</summary>
    public string Status => FlightText.Drilling(context.Drill.Depth, context.Drill.Plan.Length);

    public StatusLight Light => null;

    public StateOutcome Enter()
    {
        DrillRun run = context.Drill;
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.GiveUp); // the player wants it home
        StuckScan.Log(context, "stuck");
        int pick = run.Escapes.Next(run.BlockedDepth);
        string spot = $"stall {run.Escapes.StallsHere} at this spot, depth={run.BlockedDepth:0.000}, " +
                   $"{(run.BlockedInOre ? "ore" : "no ore")} ahead, {run.DescribeDrift()}";
        if (pick == EscapePolicy.GoBack)
        {
            run.StuckText = FlightText.Stuck(run.BlockedInOre, run.BlockedDepth, run.Plan.Length);
            FlightLog.Info($"{context.Tag} STUCK {spot}: no escape left, going back");
            return StateOutcome.Raise(FlightSignal.GiveUp);
        }
        run.Escape = (EscapeMethod)(pick % 2); // the circle and the remove take turns
        FlightLog.Info($"{context.Tag} STUCK {spot}: trying {run.Escape}");
        return StateOutcome.Raise(FlightSignal.Escape);
    }

    public StateOutcome Tick(double dt) => StateOutcome.Fail(StopReason.Error);
}
