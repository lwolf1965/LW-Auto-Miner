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
    private StartRefusal? blocked;

    public WaitUnloadState(FlightContext context) => this.context = context;

    /// <summary>With the reason, once unloading is over and the next trip still cannot start.</summary>
    public string Status => blocked is { } refusal ? FlightText.UnloadWaitingBecause(refusal) : FlightText.UnloadWaiting;

    public StatusLight Light => StatusLights.Waiting;

    public StateOutcome Enter()
    {
        var run = context.Drill;
        var repeat = MiningScenario.TestRestart
            ? TestRestartRule.Repeats(run != null, context.Recalled, run?.StuckText != null)
            : context.CargoFull && !context.Recalled && run?.StuckText == null;
        FlightLog.Info($"{context.Tag} HOME trip over: cargoFull={context.CargoFull} dockPressed={context.Recalled} " +
                       $"stuck={run?.StuckText ?? "no"} testRestart={MiningScenario.TestRestart} " +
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
        var step = checkAge;
        checkAge = 0;

        var (mined, other) = MinedCargo.Read(context.Miner);
        var content = $"to unload: {Describe(mined)}; stays: {Describe(other)}";
        var load = ShipAccess.ReadCargoLoad(context.Miner);
        if (MiningScenario.TestRestart)
            content += $"; cargo {load.Tonnes:0} / {load.MaxTonnes?.ToString("0") ?? "unknown"} t, " +
                       $"free {TestRestartRule.FreeTonnes(load)?.ToString("0") ?? "unknown"} t";
        if (content != shownContent)
        {
            shownContent = content;
            FlightLog.Info($"{context.Tag} WAIT {content}");
        }
        emptySeconds = mined.Count == 0 && looseSeconds == 0 ? emptySeconds + step : 0;
        var ready = MiningScenario.TestRestart
            ? testRestart.Ready(load, looseSeconds == 0, step)
            : emptySeconds >= EmptySeconds;
        if (ready) return NextTrip();
        blocked = null;
        return StateOutcome.Running;
    }

    private StateOutcome NextTrip()
    {
        var plan = Preflight.Check(context.Scan, context.Miner, ProbeEngine.Ore, out var refusal);
        if (plan == null)
        {
            var problem = FlightText.Refused(refusal);
            if (refusal.Problem == StartProblem.NoOreDetected) return NoOre(problem);
            if (problem != shownProblem) FlightLog.Info($"{context.Tag} WAIT ready, but cannot start: {problem}");
            shownProblem = problem;
            blocked = refusal;
            return StateOutcome.Running;
        }
        var ore = context.Target.Ore;
        var target = OreTargets.Nearest(context.Scan, context.Miner, ProbeEngine.Ore, ore,
            ShipAccess.BoxCentre(context.Grid));
        if (target is not { } marker) return NoOre($"no marker for ore '{ore}'");
        context.StartTrip(plan, marker);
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
