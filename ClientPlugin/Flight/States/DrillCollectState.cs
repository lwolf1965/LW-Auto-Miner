using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// At ore: collect while the nose circles, because a straight collect cut is smaller than the ship. Before the next
/// state the ship turns straight again.
/// </summary>
internal sealed class DrillCollectState : IFlightState
{
    private enum Part { Circle, Straighten, Halt }

    private const double OreInterval = 0.1;
    private const double CargoInterval = 0.5;

    private readonly FlightContext context;
    private CircleDrive circle;
    private ProgressWatch progress;
    private GapWatch gap;
    private Part part = Part.Circle;
    private FlightSignal? next; // null: the flight goes on to the end of drilling
    private double startDepth, startCargo, noOreSeconds, oreAge, cargoAge;
    private readonly BodyRescan bodySearch = new();

    public DrillCollectState(FlightContext context) => this.context = context;

    private DrillRun Run => context.Drill;

    public string Status => FlightText.Drilling(Run.Depth, Run.Plan.Length);

    public StatusLight Light => StatusLights.Collect;

    public void Resumed() => circle?.Resumed();

    public StateOutcome Enter()
    {
        startDepth = Run.Depth;
        Run.NoteCollect();
        startCargo = ShipAccess.ReadCargoLoad(context.Miner).CargoMass;
        circle = new CircleDrive(context);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, MiningScenario.CircleNoProgressSeconds);
        gap = new GapWatch(context);
        FlightLog.Info($"{context.Tag} DRILL mode Collect at depth={startDepth:0.000}, speed={ShipAccess.Velocity(context.Grid).Length():0.000}: " +
                       $"nose circle {MiningScenario.CircleDegrees:0} deg, {MiningScenario.CircleTurnSeconds:0} s per turn, " +
                       $"cargo {startCargo:0} kg, {Run.DescribeDrift()}");
        return Run.Drills.TryStart(DrillMode.Collect) ? StateOutcome.Running : StateOutcome.Fail(StopReason.Error);
    }

    public StateOutcome Tick(double dt) => part switch
    {
        Part.Circle => Drill(dt),
        Part.Straighten => Straighten(dt),
        _ => circle.Halt(dt) ? Leave() : StateOutcome.Running
    };

    private StateOutcome Drill(double dt)
    {
        var step = circle.Circle(dt);
        if (FlightMath.IsContactLimit(step.Failure)) return StartHalt($"limit {step.Failure}");
        if (step.Failure != StopReason.None) return step;

        var depth = Run.Depth;
        oreAge += dt;
        cargoAge += dt;
        bodySearch.Tick(Run.Bodies, dt);
        if (oreAge >= OreInterval)
        {
            noOreSeconds = Look().Collect ? 0 : noOreSeconds + oreAge;
            oreAge = 0;
        }

        if (context.Recalled) return StartStraighten(null, "stop button");
        if (depth >= Run.Plan.Length) return StartStraighten(null, "far side of the ore box reached");
        if (gap.Open(dt)) return StartStraighten(FlightSignal.GapAhead, "open space ahead");
        if (cargoAge >= CargoInterval)
        {
            cargoAge = 0;
            var load = ShipAccess.ReadCargoLoad(context.Miner);
            FlightLog.Info($"{context.Tag} CARGO depth={depth:0.000} noProgress={progress.Seconds:0.0} s noOre={noOreSeconds:0.0} s " +
                           $"drills={Run.Drills.Describe()}: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0") ?? "unknown"} kg");
            if (load.Full)
            {
                context.CargoFull = true;
                return StartStraighten(null, "cargo limit reached");
            }
        }
        if (noOreSeconds >= MiningScenario.CircleClearSeconds)
            return StartStraighten(FlightSignal.NoOreAhead, $"no ore ahead for {MiningScenario.CircleClearSeconds:0} s");
        if (progress.Stalled(depth, dt))
            return StartStraighten(FlightSignal.Blocked, $"no progress for {MiningScenario.CircleNoProgressSeconds:0} s");
        return StateOutcome.Running;
    }

    private OreReport Look() =>
        OreAhead.Look(context.Miner, Run.Bodies.Found, (Vector3D)context.Line,
            MiningScenario.OreLookAhead);

    private StateOutcome StartStraighten(FlightSignal? then, string why)
    {
        if (then == FlightSignal.Blocked) MarkBlocked();
        End(why);
        (next, part) = (then, Part.Straighten);
        return StateOutcome.Running;
    }

    /// <summary>At a limit the ship cannot be turned straight here: it only stops.</summary>
    private StateOutcome StartHalt(string why)
    {
        MarkBlocked();
        End(why);
        (next, part) = (FlightSignal.Blocked, Part.Halt);
        return StateOutcome.Running;
    }

    private StateOutcome Straighten(double dt)
    {
        var step = circle.Straighten(dt, out var done);
        if (FlightMath.IsContactLimit(step.Failure))
        {
            FlightLog.Info($"{context.Tag} CIRCLE limit {step.Failure} while straightening, {Run.DescribeDrift()}");
            if (next != FlightSignal.Blocked) MarkBlocked();
            (next, part) = (FlightSignal.Blocked, Part.Halt);
            return StateOutcome.Running;
        }
        if (step.Failure != StopReason.None) return step;
        return done ? Leave() : StateOutcome.Running;
    }

    private void MarkBlocked()
    {
        Run.BlockedDepth = Run.Depth;
        Run.BlockedInOre = Look().OreSeen;
    }

    private void End(string why)
    {
        Run.Drills.Stop();
        var cargo = ShipAccess.ReadCargoLoad(context.Miner).CargoMass;
        FlightLog.Info($"{context.Tag} CIRCLE end ({why}): depth={Run.Depth:0.000} (gained {Run.Depth - startDepth:0.000}), " +
                       $"turns {circle.TurnsMade:0.00}, largest nose angle reached {circle.ReachedMost:0.0} of " +
                       $"{MiningScenario.CircleDegrees:0} deg, pushes {circle.Pushes}, " +
                       $"cargo {cargo:0} kg (gained {cargo - startCargo:0}), {Run.DescribeDrift()}");
    }

    /// <summary>After Stop only the stuck handling still gets its signal.</summary>
    private StateOutcome Leave() =>
        next is { } signal && (signal == FlightSignal.Blocked || !context.Recalled)
            ? StateOutcome.Raise(signal)
            : StateOutcome.Completed;
}
