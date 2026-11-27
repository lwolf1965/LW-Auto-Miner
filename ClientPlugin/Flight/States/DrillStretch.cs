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
    private bool blocked;

    public DrillStretch(FlightContext context) => this.context = context;

    public double Depth => leg == null ? startDepth : startDepth + leg.Along;
    public bool Braking => leg is { Braking: true };

    /// <summary>True also when the data cannot be read.</summary>
    public bool OreFound { get; private set; }
    public string Why { get; private set; }

    public void Resumed() => leg?.Resumed();

    /// <summary>Running: the stretch has begun. Completed: nothing is left to drill.</summary>
    public StateOutcome Begin()
    {
        if (context.Drill == null && !TryBeginRun()) return StateOutcome.Fail(StopReason.Error);
        run = context.Drill;
        startDepth = run.Depth;
        if (context.Recalled) return StateOutcome.Completed;
        var (direction, distance) = run.WayTo(run.Plan.Length);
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
        if (context.Recalled) leg.EndHere("stop button");
        bodySearch.Tick(run.Bodies, dt, allowed: !leg.Braking);
        if (!leg.Braking && gap.Open(dt))
        {
            // The travel state goes on from here with its own stretch; the ship keeps moving.
            run.Drills.Stop();
            LogCargo($"drill stretch ended at depth={Depth:0.000} for a gap", ShipAccess.ReadCargoLoad(context.Miner));
            return StateOutcome.Raise(FlightSignal.GapAhead);
        }
        if (!leg.Braking && oreAge >= OreInterval) CheckAhead();
        if (!leg.Braking && cargoAge >= CargoInterval)
        {
            cargoAge = 0;
            var load = ShipAccess.ReadCargoLoad(context.Miner);
            LogCargo($"depth={Depth:0.000} noProgress={progress.Seconds:0.0} s restarts={leg.Restarts} " +
                     $"drills={run.Drills.Describe()}", load);
            if (load.Full)
            {
                context.CargoFull = true;
                leg.EndHere("cargo limit reached");
            }
        }
        if (!leg.Braking && progress.Stalled(leg.Along, dt))
        {
            var ahead = Look();
            blocked = true;
            run.BlockedDepth = Depth;
            run.BlockedInOre = ahead.OreSeen;
            leg.EndHere($"no progress for {FlightLimits.NoProgressSeconds:0} s at depth={Depth:0.000} in Remove mode; " +
                        $"ahead: {ahead.Describe()}");
        }

        var step = leg.Tick(dt, context.MotherSpeed);
        if (!blocked && leg.LimitHit != StopReason.None)
        {
            blocked = true;
            run.BlockedDepth = Depth;
            run.BlockedInOre = Look().OreSeen;
            FlightLog.Info($"{context.Tag} DRILL contact limit {leg.LimitHit} at depth={Depth:0.000}, {run.DescribeDrift()}: stuck handling");
        }
        if (leg.Braking) run.Drills.Stop();
        if (!step.Arrived) return StateOutcome.From(step);

        run.Drills.Stop();
        var last = ShipAccess.ReadCargoLoad(context.Miner);
        context.CargoFull |= last.Full;
        LogCargo($"drill stretch ended at depth={Depth:0.000}, restarts={leg.Restarts}", last);
        return blocked ? StateOutcome.Raise(FlightSignal.Blocked) : StateOutcome.Completed;
    }

    private OreReport Look() =>
        OreAhead.Look(context.Miner, run.Bodies.Found, (Vector3D)context.Line, MiningScenario.OreLookAhead);

    /// <summary>After an escape ore is not looked for up to a depth.</summary>
    private void CheckAhead()
    {
        oreAge = 0;
        var forced = Depth < run.RemoveUntil;
        var ahead = forced ? null : Look();
        OreFound = ahead is { Collect: true };
        Why = forced ? $"removing after an escape up to depth {run.RemoveUntil:0.0}" : $"ahead: {ahead.Describe()}";
    }

    private bool TryBeginRun()
    {
        var grid = context.Grid;
        var centre = ShipAccess.BoxCentre(grid);
        var direction = (Vector3D)context.Line;
        if (!DrillPlan.TryCrossBox(centre, direction, context.Target.Position, context.Target.BoxSize, out var near, out var far))
        {
            FlightLog.Error($"{context.Tag} DRILL PLAN the drill line does not cross the ore box");
            return false;
        }
        if (DrillNose.Reach(context.Miner, DrillMode.Collect, centre, direction) is not { } reach)
        {
            FlightLog.Error($"{context.Tag} DRILL PLAN the drill cuts could not be read (no drill, or not a sphere)");
            return false;
        }
        if (!DrillPlan.TryMake(near, far, reach, out var plan))
        {
            FlightLog.Error($"{context.Tag} DRILL PLAN the far side of the box is already reached ({far:0.00} m ahead)");
            return false;
        }
        FlightLog.Info($"{context.Tag} DRILL PLAN box enters {plan.BoxNear:0.00} m and leaves {plan.BoxFar:0.00} m ahead of the ship box centre; " +
                       $"collect cut reach {plan.CollectReach:0.00}; length {plan.Length:0.00} m; nearest rock seen {context.RockAhead:0.00} m ahead");

        var bodies = new VoxelBodies(context.Session, grid);
        bodies.Scan(VoxelBodies.Rays);
        var start = ShipAccess.Transform(grid);
        FlightLog.Info($"{context.Tag} DRILL START POSE position=({start.Position.X:0.000}, {start.Position.Y:0.000}, {start.Position.Z:0.000}) " +
                       $"orientation={start.Orientation}; asteroid bodies found: {bodies.Found.Count}");
        context.Drill = new DrillRun(context, plan, start, new DrillSwitch(context.Tag, context.Miner), bodies);
        LogCargo("before drilling", ShipAccess.ReadCargoLoad(context.Miner));
        OreLeft.Log(context, context.Drill, "at drill start");
        return true;
    }

    private void LogCargo(string when, CargoLoad load) =>
        FlightLog.Info($"{context.Tag} CARGO {when}: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0") ?? "unknown"} kg");
}
