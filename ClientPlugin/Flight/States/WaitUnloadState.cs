using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Docked. After a full-cargo trip waits until the player or a cargo mod has taken out ore and stone, then starts the
/// next trip; else the flight ends. While <see cref="MiningScenario.TestRestart"/> is on, <see cref="TestRestartRule"/>
/// decides instead.
/// </summary>
internal sealed class WaitUnloadState : IFlightState
{
    private const double CheckInterval = 0.5;
    private const double EmptySeconds = 3;      // empty this long before the next trip
    private const double UndockedSeconds = 2;   // not connected this long: someone took the miner

    private readonly FlightContext context;
    private double checkAge = CheckInterval, emptySeconds, looseSeconds;
    private readonly TestRestartRule testRestart = new();
    private string shownContent, shownProblem;
    private bool unknownNoted;
    private StartRefusal? blocked;

    public WaitUnloadState(FlightContext context) => this.context = context;

    /// <summary>With the reason, once unloading is over and the next trip still cannot start.</summary>
    public string Status => blocked is { } refusal ? FlightText.UnloadWaitingBecause(refusal) : FlightText.UnloadWaiting;

    public StatusLight Light => StatusLights.Waiting;

    public StateOutcome Enter()
    {
        DrillRun run = context.Drill;
        bool wentOn = context.TakeContinuesMining();
        bool repeat = MiningScenario.TestRestart
            ? TestRestartRule.Repeats(run != null || wentOn, context.Recalled, run?.StuckText != null)
            : context.CargoFull && !context.Recalled && run?.StuckText == null;
        // A used-up line ends the work unless another line may be tried.
        repeat &= run?.LineUsedUp != true || context.CargoFull && context.CanAddLine;
        FlightLog.Info($"{context.Tag} HOME trip over: cargoFull={context.CargoFull} dockPressed={context.Recalled} " +
                       $"stuck={run?.StuckText ?? "no"} lineUsedUp={run?.LineUsedUp == true} lines={context.Lines?.Count ?? 0} testRestart={MiningScenario.TestRestart} " +
                       $"-> {(repeat ? "wait for unloading" : "finish")}");
        return repeat ? StateOutcome.Running : StateOutcome.Completed;
    }

    public StateOutcome Tick(double dt)
    {
        if (context.Recalled) return StateOutcome.Completed;

        looseSeconds = context.DockedOnMother ? 0 : looseSeconds + dt;
        if (looseSeconds >= UndockedSeconds)
        {
            FlightLog.Info($"{context.Tag} WAIT the miner was undocked: the flight is over");
            context.TakenFromDock = true;
            return StateOutcome.Completed;
        }

        checkAge += dt;
        if (checkAge < CheckInterval) return StateOutcome.Running;
        double step = checkAge;
        checkAge = 0;

        (SortedDictionary<string, double> mined, SortedDictionary<string, double> other) = MinedCargo.Read(context.Miner);
        string content = $"to unload: {Describe(mined)}; stays: {Describe(other)}";
        CargoLoad load = ShipAccess.ReadCargoLoad(context.Miner);
        if (MiningScenario.TestRestart)
            content += $"; cargo {load.Tonnes:0} / {load.MaxTonnes?.ToString("0") ?? "unknown"} t, " +
                       $"free {TestRestartRule.FreeTonnes(load)?.ToString("0") ?? "unknown"} t";
        if (load.MaxMass == null && !unknownNoted)
        {
            unknownNoted = true;
            FlightLog.Info($"{context.Tag} WAIT no cargo limit: no thrust is read in the dock (thrusters off?); the next trip starts when the hold is empty");
        }
        if (content != shownContent)
        {
            shownContent = content;
            FlightLog.Info($"{context.Tag} WAIT {content}");
        }
        emptySeconds = mined.Count == 0 && looseSeconds == 0 ? emptySeconds + step : 0;
        bool ready = MiningScenario.TestRestart
            ? testRestart.Ready(load, looseSeconds == 0, step)
            : emptySeconds >= EmptySeconds;
        if (ready) return NextTrip();
        blocked = null;
        return StateOutcome.Running;
    }

    private StateOutcome NextTrip()
    {
        FlightPlan plan = Preflight.Check(context.Session, context.Scan, context.Miner, ProbeEngine.Ore, out StartRefusal refusal);
        if (plan == null)
        {
            string problem = FlightText.Refused(refusal);
            if (refusal.Problem == StartProblem.NoOreDetected) return NoOre(problem);
            if (problem != shownProblem) FlightLog.Info($"{context.Tag} WAIT ready, but cannot start: {problem}");
            shownProblem = problem;
            blocked = refusal;
            return StateOutcome.Running;
        }
        // The same deposit again: the marker of this ore nearest to the one of this trip, not to the miner.
        OreTarget last = context.Target;
        IEnumerable<OrePoint> free = OrePoints
            .MarkUsed(OreTargets.List(context.Scan, context.Miner, ProbeEngine.Ore), context.Traffic.TargetsExcept(context.Key))
            .Where(p => p.UsedBy == null);
        OrePoint point = OrePoints.NextTrip(free, last.Ore, last.Position, context.Ores.Known,
            target => context.Ores.CountNow(context.Session, context.Miner, target), context.Settings.MinCells,
            context.Drill?.Drills.Names);
        if (point == null)
            return NoOre($"no free marker for ore '{last.Ore}' with {context.Settings.MinCells} ore cells or more");
        FlightLog.Info($"{context.Tag} WAIT next marker is {(point.Target.Position - last.Position).Length():0.0} m " +
                       $"from the one of this trip: {point.Amount.State}, {point.Amount.Cells} ore cells");
        context.StartTrip(plan, point.Target);
        return StateOutcome.Raise(FlightSignal.NextTrip);
    }

    private StateOutcome NoOre(string why)
    {
        FlightLog.Info($"{context.Tag} WAIT no next trip: {why}");
        context.DoneReason = DoneReason.NoOre;
        return StateOutcome.Completed;
    }

    private static string Describe(SortedDictionary<string, double> items) =>
        items.Count == 0 ? "nothing" : string.Join(", ", items.Select(i => $"{i.Key} {i.Value:0.##}"));
}
