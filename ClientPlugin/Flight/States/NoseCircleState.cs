using System;

namespace ClientPlugin.Flight;

/// <summary>
/// The first escape, after backing off: creep forward with the nose circling, which widens the hole. Collects if ore
/// was ahead when stuck, else removes. A limit here counts as stuck again.
/// </summary>
internal sealed class NoseCircleState : IFlightState
{
    private enum Part { Circle, Straighten, Halt }

    private const double CargoInterval = 0.5;

    private readonly FlightContext context;
    private CircleDrive circle;
    private Part part = Part.Circle;
    private ProgressWatch progress;
    private GapWatch gap;
    private double startDepth, startCargo, cargoAge;
    private readonly CargoStall stall = new();
    private readonly CargoGrowth growth = new();

    public NoseCircleState(FlightContext context) => this.context = context;

    public string Status => FlightText.Drilling(Run.Depth, Run.Plan.Length);

    public StatusLight Light => StatusLights.Circle;

    public void Resumed() => circle?.Resumed();

    private DrillRun Run => context.Drill;

    private double Target => Math.Min(Run.BlockedDepth + MiningScenario.PastStuck, Run.Plan.Length);

    public StateOutcome Tick(double dt) => part switch
    {
        Part.Circle => Circle(dt),
        Part.Straighten => Straighten(dt),
        _ => circle.Halt(dt) ? StateOutcome.Raise(FlightSignal.Blocked) : StateOutcome.Running
    };

    public StateOutcome Enter()
    {
        startDepth = Run.Depth;
        startCargo = ShipAccess.ReadCargoLoad(context.Miner).CargoMass;
        progress = new ProgressWatch(FlightLimits.ProgressDistance, MiningScenario.CircleNoProgressSeconds);
        circle = new CircleDrive(context);
        gap = new GapWatch(context);
        DrillMode mode = Run.BlockedInOre ? DrillMode.Collect : DrillMode.Remove;
        FlightLog.Info($"{context.Tag} CIRCLE start (escape) at depth={startDepth:0.000}, {mode} mode, angle {MiningScenario.CircleDegrees:0} deg, " +
                       $"{MiningScenario.CircleTurnSeconds:0} s per turn, up to depth {Target:0.000}, cargo {startCargo:0} kg, {Run.DescribeDrift()}");
        if (mode == DrillMode.Collect) Run.NoteCollect();
        return Run.Drills.TryStart(mode) ? StateOutcome.Running : StateOutcome.Fail(StopReason.Error);
    }

    private StateOutcome Circle(double dt)
    {
        cargoAge += dt;
        StateOutcome step = circle.Circle(dt);
        if (FlightMath.IsContactLimit(step.Failure)) return StartHalt($"limit {step.Failure}");
        if (step.Failure != StopReason.None) return step;
        double depth = Run.Depth;

        string end = null;
        if (context.Recalled) end = "dock button";
        else if (depth >= Target) end = "target depth reached";
        else if (gap.Open(dt)) end = "open space ahead";
        else if (progress.Stalled(depth, dt)) end = $"no progress for {MiningScenario.CircleNoProgressSeconds:0} s";
        else if (circle.CircleSeconds > MiningScenario.CircleTimeLimit) end = "circle time is up";
        if (end == null && cargoAge >= CargoInterval)
        {
            double elapsed = cargoAge;
            cargoAge = 0;
            CargoLoad load = ShipAccess.ReadCargoLoad(context.Miner);
            bool soon = growth.FullSoon(load, elapsed);
            if (soon && !load.Full)
                FlightLog.Info($"{context.Tag} CARGO growing {growth.RateKgPerSecond:0} kg/s: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0")} kg, stopping early");
            if (load.Full || soon || stall.Full(load, elapsed))
            {
                context.CargoFull = true;
                end = "cargo limit reached";
            }
        }
        if (end == null) return StateOutcome.Running;

        End(end);
        part = Part.Straighten;
        return StateOutcome.Running;
    }

    private StateOutcome Straighten(double dt)
    {
        StateOutcome step = circle.Straighten(dt, out bool done);
        if (FlightMath.IsContactLimit(step.Failure))
        {
            FlightLog.Info($"{context.Tag} CIRCLE limit {step.Failure} while straightening");
            Run.BlockedDepth = Run.Depth;
            part = Part.Halt;
            return StateOutcome.Running;
        }
        if (step.Failure != StopReason.None) return step;
        if (!done) return StateOutcome.Running;
        FlightLog.Info($"{context.Tag} ESCAPE {Run.Escape}: now at depth={Run.Depth:0.000}, {Run.DescribeDrift()}");
        return StateOutcome.Raise(FlightSignal.Resume);
    }

    private StateOutcome StartHalt(string why)
    {
        Run.BlockedDepth = Run.Depth;
        End(why);
        part = Part.Halt;
        return StateOutcome.Running;
    }

    private void End(string why)
    {
        Run.Drills.Stop();
        double cargo = ShipAccess.ReadCargoLoad(context.Miner).CargoMass;
        FlightLog.Info($"{context.Tag} CIRCLE end ({why}): depth={Run.Depth:0.000} (gained {Run.Depth - startDepth:0.000}), " +
                       $"{circle.Describe()}, " +
                       $"cargo {cargo:0} kg (gained {cargo - startCargo:0}), {Run.DescribeDrift()}");
    }
}
