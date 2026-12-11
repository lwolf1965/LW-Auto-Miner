using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// A straight stretch in remove mode towards the far side of the ore box. It reports ore ahead of the remove cuts (<see
/// cref="OreFound"/>) to its state. The first stretch of a trip also plans the drilling.
/// </summary>
internal sealed class DrillStretch
{
    private const double OreInterval = 0.1;
    private const double CargoInterval = 0.5;
    private const double ArrivedDistance = 0.2;

    private readonly FlightContext context;
    private DrillRun run;
    private StraightLeg leg;
    private GapWatch gap;
    private ProgressWatch progress;
    private double startDepth, oreAge = OreInterval, cargoAge = CargoInterval;
    private readonly BodyRescan bodySearch = new();
    private readonly LineOreWatch lineOre;
    private bool blocked;
    private readonly CargoGrowth growth = new();

    public DrillStretch(FlightContext context)
    {
        this.context = context;
        lineOre = new LineOreWatch(context);
    }

    public double Depth => leg == null ? startDepth : startDepth + leg.Along;
    public bool Braking => leg is { Braking: true };

    /// <summary>True also when the data cannot be read.</summary>
    public bool OreFound { get; private set; }
    public string Why { get; private set; }

    public void Resumed() => leg?.Resumed();

    /// <summary>Running: the stretch has begun. Completed: nothing is left to drill.</summary>
    public StateOutcome Begin()
    {
        bool first = context.Drill == null;
        if (first && !TryBeginRun()) return StateOutcome.Fail(StopReason.Error);
        run = context.Drill;
        startDepth = run.Depth;
        if (context.Recalled) return StateOutcome.Completed;
        if (first && FirstLineIsMined()) return StateOutcome.Raise(FlightSignal.LineUsedUp);
        (Vector3 direction, double distance) = run.WayTo(run.Plan.Length);
        if (distance < ArrivedDistance || startDepth >= run.Plan.Length) return StateOutcome.Completed;

        leg = context.InRockLeg(context.Plan.Nose, direction, MiningScenario.Drilling(distance), contactEndsLeg: true);
        if (!leg.TryBegin()) return StateOutcome.Fail(StopReason.NoThrust);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        gap = new GapWatch(context);
        CheckAhead();
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        oreAge += dt;
        cargoAge += dt;
        if (context.Recalled) leg.EndHere("dock button");
        bodySearch.Tick(run.Bodies, dt, allowed: !leg.Braking);
        if (!leg.Braking && gap.Open(dt)) return EndForGap();
        LookForReasonsToEnd(dt);

        StepState step = leg.Tick(dt, context.MotherSpeed);
        NoteContactLimit();
        if (leg.Braking) run.Drills.Stop();
        return step.Arrived ? End() : StateOutcome.From(step);
    }

    /// <summary>The travel state goes on from here with its own stretch; the ship keeps moving.</summary>
    private StateOutcome EndForGap()
    {
        run.Drills.Stop();
        LogCargo($"drill stretch ended at depth={Depth:0.000} for a gap", ShipAccess.ReadCargoLoad(context.Miner));
        return StateOutcome.Raise(FlightSignal.GapAhead);
    }

    /// <summary>Each of these may end the leg; a braking leg is left alone.</summary>
    private void LookForReasonsToEnd(double dt)
    {
        if (!leg.Braking && oreAge >= OreInterval) CheckAhead();
        if (!leg.Braking && cargoAge >= CargoInterval) CheckCargo();
        // After an escape the ship first removes its way past the place, with or without ore further on.
        if (!leg.Braking && Depth >= run.RemoveUntil && lineOre.Over(run, dt))
            leg.EndHere("no ore the collect cuts can reach on the rest of the line");
        if (!leg.Braking && progress.Stalled(leg.Along, dt)) EndStalled();
    }

    private void CheckCargo()
    {
        double elapsed = cargoAge;
        cargoAge = 0;
        CargoLoad load = ShipAccess.ReadCargoLoad(context.Miner);
        LogCargo($"depth={Depth:0.000} noProgress={progress.Seconds:0.0} s restarts={leg.Restarts} " +
                 $"{lineOre.Describe()} drills={run.Drills.Describe()}", load);
        bool soon = growth.FullSoon(load, elapsed);
        if (soon && !load.Full)
            FlightLog.Info($"{context.Tag} CARGO growing {growth.RateKgPerSecond:0} kg/s: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0")} kg, stopping early");
        if (!load.Full && !soon) return;
        context.CargoFull = true;
        leg.EndHere("cargo limit reached");
    }

    private void EndStalled()
    {
        OreReport ahead = Look();
        NoteBlocked(ahead.OreSeen);
        leg.EndHere($"no progress for {FlightLimits.NoProgressSeconds:0} s at depth={Depth:0.000} in Remove mode; " +
                    $"ahead: {ahead.Describe()}");
    }

    private void NoteContactLimit()
    {
        if (blocked || leg.LimitHit == StopReason.None) return;
        NoteBlocked(Look().OreSeen);
        FlightLog.Info($"{context.Tag} DRILL contact limit {leg.LimitHit} at depth={Depth:0.000}, {run.DescribeDrift()}: stuck handling");
    }

    private void NoteBlocked(bool oreSeen)
    {
        blocked = true;
        run.BlockedDepth = Depth;
        run.BlockedInOre = oreSeen;
    }

    private StateOutcome End()
    {
        run.Drills.Stop();
        CargoLoad last = ShipAccess.ReadCargoLoad(context.Miner);
        context.CargoFull |= last.Full;
        LogCargo($"drill stretch ended at depth={Depth:0.000}, restarts={leg.Restarts}", last);
        return blocked ? StateOutcome.Raise(FlightSignal.Blocked) : StateOutcome.Completed;
    }

    private OreReport Look() =>
        OreAhead.Look(context.Miner, run.Bodies.Found, context.Line, MiningScenario.OreLookAhead);

    /// <summary>After an escape ore is not looked for up to a depth.</summary>
    private void CheckAhead()
    {
        oreAge = 0;
        bool forced = Depth < run.RemoveUntil;
        OreReport ahead = forced ? null : Look();
        OreFound = ahead is { Collect: true };
        Why = forced ? $"removing after an escape up to depth {run.RemoveUntil:0.0}" : $"ahead: {ahead.Describe()}";
    }

    /// <summary>The first line of a new flight is mostly mined out already: the miner goes to a place with more ore.</summary>
    private bool FirstLineIsMined()
    {
        LineBook lines = context.Lines;
        if (lines?.Array == null || !lines.Array.FirstIsPoor(context.Settings.MinCells, MiningScenario.BetterLineFactor)) return false;
        FlightLog.Info($"{context.Tag} DRILL the first line holds few ore cells, another place holds more: starting there");
        lines.FinishCurrent();
        return true;
    }

    private bool TryBeginRun()
    {
        CubeGridComponent grid = context.Grid;
        Vector3D centre = ShipAccess.BoxCentre(grid);
        Vector3D direction = context.Line;
        if (!DrillPlan.TryCrossBox(centre, direction, context.Target.Position, context.Target.BoxSize,
            out double near, out double far))
        {
            FlightLog.Error($"{context.Tag} DRILL PLAN the drill line does not cross the ore box");
            return false;
        }
        if (DrillNose.Reach(context.Miner, DrillMode.Collect, centre, direction) is not { } reach)
        {
            FlightLog.Error($"{context.Tag} DRILL PLAN the drill cuts could not be read (no drill, or not a sphere)");
            return false;
        }
        if (!DrillPlan.TryMake(near, far, reach, out DrillPlan plan))
        {
            FlightLog.Error($"{context.Tag} DRILL PLAN the far side of the box is already reached ({far:0.00} m ahead)");
            return false;
        }
        FlightLog.Info($"{context.Tag} DRILL PLAN box enters {plan.BoxNear:0.00} m and leaves {plan.BoxFar:0.00} m ahead of the ship box centre; " +
                       $"collect cut reach {plan.CollectReach:0.00}; length {plan.Length:0.00} m; nearest rock seen {context.RockAhead:0.00} m ahead");

        VoxelBodies bodies = new(context.Session, grid);
        bodies.Scan(VoxelBodies.Rays);
        bodies.CastAlong(centre, context.Line, plan.BoxFar + MiningScenario.BodyRayExtra, MiningScenario.BodyRaySpread);
        WorldTransform start = ShipAccess.ShipTransform(grid);
        FlightLog.Info($"{context.Tag} DRILL START POSE position=({start.Position.X:0.000}, {start.Position.Y:0.000}, {start.Position.Z:0.000}) " +
                       $"orientation={start.Orientation}; asteroid bodies found: {bodies.Found.Count}");
        context.Drill = new DrillRun(context, plan, start, new DrillSwitch(context.Tag, context.Miner), bodies);
        context.KeepSavePoint(context.Drill);
        LogCargo("before drilling", ShipAccess.ReadCargoLoad(context.Miner));
        OreLeft.Log(context, context.Drill, "at drill start");
        return true;
    }

    private void LogCargo(string when, CargoLoad load) =>
        FlightLog.Info($"{context.Tag} CARGO {when}: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0") ?? "unknown"} kg");
}
