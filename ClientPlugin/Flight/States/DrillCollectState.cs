using System;
using Keen.VRage.Library.Mathematics;
using System.Diagnostics;

namespace ClientPlugin.Flight;

/// <summary>
/// At ore: collect while the nose circles, because a straight collect cut can be smaller than the ship. Ore is seen
/// as far as the remove cuts reach, so there can be empty space before the collect cuts: that part is flown straight.
/// Before the next state the ship turns straight again.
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
    private readonly CargoStall stall = new();
    private bool reaching, ballLogFailed;
    private readonly CostMeter ballCost = new();
    private Clear clear;
    private double clearDepth, reachSeconds, reached;
    private readonly BodyRescan bodySearch = new();
    private readonly LineOreWatch lineOre;

    public DrillCollectState(FlightContext context)
    {
        this.context = context;
        lineOre = new LineOreWatch(context);
    }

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
        reaching = true;
        LookClear();
        FlightLog.Info($"{context.Tag} REACH look at depth={startDepth:0.000}: {clear.Describe()}");
        LogBalls(toGameLog: true);
        EndReachAtMaterial();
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
        StateOutcome step = reaching ? Reach(dt) : circle.Circle(dt);
        if (FlightMath.IsContactLimit(step.Failure)) return StartHalt($"limit {step.Failure}");
        if (step.Failure != StopReason.None) return step;

        double depth = Run.Depth;
        oreAge += dt;
        cargoAge += dt;
        bodySearch.Tick(Run.Bodies, dt);
        if (oreAge >= OreInterval) CheckAhead();
        return ReasonToEnd(dt, depth) is { } ending
            ? StartStraighten(ending.Then, ending.Why)
            : StateOutcome.Running;
    }

    private void CheckAhead()
    {
        noOreSeconds = Look().Collect ? 0 : noOreSeconds + oreAge;
        oreAge = 0;
        if (!reaching) return;
        LookClear();
        EndReachAtMaterial();
    }

    /// <summary>Why collecting ends, and what the flight does then (null: the end of drilling).</summary>
    private readonly record struct Ending(FlightSignal? Then, string Why);

    /// <summary>The first reason that holds; null while collecting goes on.</summary>
    private Ending? ReasonToEnd(double dt, double depth)
    {
        if (context.Recalled) return new Ending(null, "dock button");
        if (depth >= Run.Plan.Length) return new Ending(null, "far side of the ore box reached");
        if (gap.Open(dt)) return new Ending(FlightSignal.GapAhead, "open space ahead");
        if (cargoAge >= CargoInterval && CheckCargo(depth)) return new Ending(null, "cargo limit reached");
        if (lineOre.Over(Run, dt)) return new Ending(null, "no ore the collect cuts can reach on the rest of the line");
        if (noOreSeconds >= MiningScenario.CircleClearSeconds)
            return new Ending(FlightSignal.NoOreAhead, $"no ore ahead for {MiningScenario.CircleClearSeconds:0} s");
        if (progress.Stalled(depth, dt))
            return new Ending(FlightSignal.Blocked, $"no progress for {MiningScenario.CircleNoProgressSeconds:0} s");
        return null;
    }

    /// <summary>Logs the cargo; true when it is full.</summary>
    private bool CheckCargo(double depth)
    {
        double elapsed = cargoAge;
        cargoAge = 0;
        CargoLoad load = ShipAccess.ReadCargoLoad(context.Miner);
        if (!reaching) LookClear(); // for the log only
        LogBalls(toGameLog: false);
        FlightLog.Info($"{context.Tag} CARGO depth={depth:0.000} noProgress={progress.Seconds:0.0} s noOre={noOreSeconds:0.0} s " +
                       $"part={(reaching ? "reach" : "circle")} {clear.Describe()} {lineOre.Describe()} " +
                       $"drills={Run.Drills.Describe()}: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0") ?? "unknown"} kg");
        bool full = load.Full || stall.Full(load, elapsed);
        if (full) context.CargoFull = true;
        return full;
    }

    /// <summary>Log only, see <see cref="CollectBallLog"/>. The first set also goes to the game log.</summary>
    private void LogBalls(bool toGameLog)
    {
        if (ballLogFailed || !Config.Current.Diagnostics) return;
        try
        {
            Stopwatch watch = Stopwatch.StartNew();
            Quaternion orientation = ShipAccess.GridTransform(context.Grid).Orientation;
            foreach (string line in CollectBallLog.Describe(context.Miner, Run.Bodies.Found, context.Line,
                         Vector3.Transform(Vector3.UnitX, orientation),
                         Vector3.Transform(Vector3.UnitY, orientation)))
            {
                string text = FormattableString.Invariant($"{context.Tag} depth={Run.Depth:0.000} {line}");
                if (toGameLog) FlightLog.Info(text);
                else FlightLog.Sample(text);
            }
            ballCost.Add(watch.Elapsed);
        }
        catch (Exception e)
        {
            ballLogFailed = true;
            FlightLog.Warn($"{context.Tag} BALL log stopped, the flight goes on: {e}");
        }
    }

    /// <summary>Straight at up to the drill speed, slower as the material comes near.</summary>
    private StateOutcome Reach(double dt)
    {
        reachSeconds += dt;
        double left = clear.Free - (Run.Depth - clearDepth);
        return circle.Reach(dt, ReachRules.Speed(left, MiningScenario.ReachStopShort, MiningScenario.CircleForwardSpeed,
            MiningScenario.ReachSpeed, MiningScenario.ReachBraking));
    }

    /// <summary>Once the circle has begun, the state does not go straight again.</summary>
    private void EndReachAtMaterial()
    {
        if (clear.Free > MiningScenario.ReachStopShort) return;
        reaching = false;
        reached = Run.Depth - startDepth;
        FlightLog.Info($"{context.Tag} REACH ended, circle from depth={Run.Depth:0.000}: straight {reached:0.00} m in " +
                       $"{reachSeconds:0.0} s, speed={ShipAccess.Velocity(context.Grid).Length():0.000}, {clear.Describe()}");
    }

    /// <summary>
    /// Empty space ahead of the collect cuts and, because they may be narrower than the ship, in the ship's own path.
    /// </summary>
    private void LookClear()
    {
        const double range = MiningScenario.ReachLookAhead;
        (bool Known, double? Distance) cuts = CollectAhead.Look(context.Miner, Run.Bodies.Found, context.Line, range);
        (bool Known, double? Distance) ship = context.RockInDrillPath()
            .InData(context.Plan.Nose, context.Line, Run.Start.Orientation, range);
        // Rays also see what the asteroid data does not hold, as a grid.
        double? hit = context.DrillPathCheck().Find(context.Plan.Nose, context.Line, range).InTheWay?.Distance;
        clear = new Clear(cuts.Known && ship.Known, cuts.Distance, GapRules.Nearer(ship.Distance, hit));
        clearDepth = Run.Depth;
    }

    /// <summary>Distances to the first material; null: none within the range.</summary>
    private readonly record struct Clear(bool Known, double? Cuts, double? Ship)
    {
        /// <summary>No data counts as material right ahead: the state circles.</summary>
        public double Free => !Known ? 0 : GapRules.Nearer(Cuts, Ship) ?? MiningScenario.ReachLookAhead;

        public string Describe() => !Known ? "material ahead: no asteroid data" :
            $"material ahead: collect path {Cuts?.ToString("0.0") ?? "clear"}, ship path {Ship?.ToString("0.0") ?? "clear"}";
    }

    private OreReport Look() =>
        OreAhead.Look(context.Miner, Run.Bodies.Found, context.Line, MiningScenario.OreLookAhead);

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
        StateOutcome step = circle.Straighten(dt, out bool done);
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
        FlightLog.Info($"{context.Tag} COST collect ball log: {ballCost.Describe()}");
        Run.Drills.Stop();
        if (reaching) reached = Run.Depth - startDepth;
        double cargo = ShipAccess.ReadCargoLoad(context.Miner).CargoMass;
        FlightLog.Info($"{context.Tag} CIRCLE end ({why}): depth={Run.Depth:0.000} (gained {Run.Depth - startDepth:0.000}), " +
                       $"straight first {reached:0.00} m, {circle.Describe()}, " +
                       $"cargo {cargo:0} kg (gained {cargo - startCargo:0}), {Run.DescribeDrift()}");
    }

    /// <summary>After Dock only the stuck handling still gets its signal.</summary>
    private StateOutcome Leave() =>
        next is { } signal && (signal == FlightSignal.Blocked || !context.Recalled)
            ? StateOutcome.Raise(signal)
            : StateOutcome.Completed;
}
