using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal enum FlightPhase { Undocking, Departing, Turning, Approaching, Done, Stopped }

/// <summary>What is needed to start a flight; made by <see cref="Preflight"/>.</summary>
/// <summary><c>Axis</c> leads out of the dock; <c>Nose</c> is where the drills look. Both are grid axes.</summary>
internal sealed record FlightPlan(
    GridInfo Miner, GridInfo Mother, ConnectorComponent Connector, Vector3 Axis, string AxisName,
    Vector3 Nose, string NoseName);

internal static class Preflight
{
    /// <summary>Returns the plan, or the status text that says why the miner cannot start.</summary>
    public static FlightPlan Check(ShipScan scan, GridInfo miner, OreProbe ore, out string problem)
    {
        problem = null;
        if (miner.MinerTag != "[M1]") problem = FlightText.NotReady("only [M1] in test 1");
        else if (scan.Miners.Count(m => m.MinerTag == "[M1]") > 1) problem = FlightText.NotReady("two grids tagged [M1]");
        else if (scan.Mothers.Count == 0) problem = FlightText.NotReady("no mother ship tag");
        else if (scan.Mothers.Count > 1) problem = FlightText.NotReady("more than one mother ship");
        if (problem != null) return null;

        var mother = scan.Mothers[0].Grid;
        var links = scan.Links.Where(l => l.Grid == miner).ToList();
        if (links.Count != 1 || links[0].OtherGrid != mother)
        {
            problem = FlightText.NotReady(links.Count > 1 ? "more than one connector locked" : "not docked on mother ship");
            return null;
        }
        var connector = links[0].Block.Entity.TryGet<ConnectorComponent>();
        var grid = miner.Grid;

        if (ShipAccess.HasPilot(miner)) problem = FlightText.NotReady("someone in cockpit");
        else if (ShipAccess.Velocity(mother.Grid).Length() > FlightLimits.MaxMotherSpeed) problem = FlightText.NotReady("mother ship moving");
        else if (ShipAccess.SteeringModeActive(grid)) problem = FlightText.NotReady("mouse-aim steering active");
        else if (!ShipAccess.HasControlData(grid)) problem = FlightText.NotReady("no flight controls");
        else if (!ShipAccess.HasWorkingGyro(miner)) problem = FlightText.NotReady("no working gyroscope");
        if (problem != null) return null;

        if (!ShipAccess.TryDepartureAxis(grid, connector, out var axis, out var axisName))
        {
            problem = FlightText.NotReady("connector direction unclear");
            return null;
        }
        // A ship that cannot push itself in all six directions is broken (Lone): no start.
        if (!ShipAccess.TryAllThrust(grid, out var thrust, out _))
        {
            problem = FlightText.NotReady("no thrust along the path");
            return null;
        }
        if (thrust.FirstMissingDirection is { } missing)
        {
            problem = FlightText.NotReady("no thrust " + missing);
            return null;
        }
        if (!DrillNose.TryFind(miner, out var nose, out var noseName))
        {
            problem = FlightText.NotReady("drill direction unclear");
            return null;
        }
        if (MinerRows.Ores(scan, miner, ore).Count == 0)
        {
            problem = FlightText.NotReady("no ore detected");
            return null;
        }
        // Last, so that the other reasons show first. Lone: no start with too much cargo; it waits to be unloaded.
        if (ShipAccess.ReadCargoLoad(miner).OverMax)
        {
            problem = FlightText.UnloadWaiting;
            return null;
        }
        return new FlightPlan(miner, mother, connector, axis, axisName, nose, noseName);
    }
}

/// <summary>
/// One run of the <see cref="MiningScenario"/>: disconnect, move straight out, turn to the ore marker, fly there and
/// stop before the rock. Runs on the server update thread. Every way out goes through <see cref="Finish"/>, which
/// writes zero input.
/// </summary>
internal sealed class MinerFlight
{
    private const double ReleaseTimeout = 3;     // s to get free after the disconnect request
    private const double SettleSeconds = 1;

    private readonly Session session;
    private readonly FlightPlan plan;
    private readonly OreTarget target;
    private readonly ShipInput input;

    private StraightLeg leg;
    private TurnStep turn;
    private double phaseSeconds, freeSeconds, flightSeconds;

    public MinerFlight(Session session, FlightPlan plan, OreTarget target)
    {
        this.session = session;
        this.plan = plan;
        this.target = target;
        input = new ShipInput(plan.Miner.MinerTag, plan.Miner.Grid);
    }

    public string Tag => plan.Miner.MinerTag;
    public CubeGridComponent Grid => plan.Miner.Grid;
    public FlightPhase Phase { get; private set; } = FlightPhase.Undocking;
    public string Status { get; private set; } = FlightText.Undocking;
    public bool Active => Phase is not (FlightPhase.Done or FlightPhase.Stopped);

    public void Start()
    {
        var centre = ShipAccess.BoxCentre(Grid);
        FlightLog.Info($"START {Tag} '{plan.Miner.Name}' ore={target.Ore} source='{target.Source}' marker=({target.Position.X:0.0}, {target.Position.Y:0.0}, " +
                       $"{target.Position.Z:0.0}) distance={Vector3D.Distance(centre, target.Position):0.0} m " +
                       $"departureAxis=ship-{plan.AxisName} nose=ship-{plan.NoseName} dampenersWereOn={ShipAccess.DampenersOn(Grid)}");
        foreach (var drill in DrillNose.Read(plan.Miner))
            FlightLog.Info($"{Tag} DRILL '{drill.Name}' origin={drill.Origin} toCut={drill.ToCut} cutForward={drill.CutForward}");
        LogLoad();
        FlightLog.Info($"{Tag} game thrust cut-off per world axis (MinSpeed) = {ShipAccess.MinSpeed(Grid)?.ToString("0.######") ?? "not found"}");
        ShipAccess.WriteMovement(Grid, Vector3.Zero);
        ShipAccess.EnsureDampenersOn(Grid);
        plan.Connector.RequestDisconnect();
    }

    /// <summary>One step. <paramref name="fresh"/> is a new scan of the world, used to see that nothing is lost.</summary>
    public void Tick(double dt, ShipScan fresh)
    {
        if (!Active) return;
        phaseSeconds += dt;

        var miner = fresh.Grids.FirstOrDefault(g => g.Grid == Grid);
        var mother = fresh.Grids.FirstOrDefault(g => g.Grid == plan.Mother.Grid);
        if (miner == null || mother == null) { Finish(StopReason.ShipLost); return; }
        if (ShipAccess.HasPilot(miner)) { Finish(StopReason.PilotInCockpit); return; }
        var motherSpeed = ShipAccess.Velocity(mother.Grid).Length();
        if (motherSpeed > FlightLimits.MaxMotherSpeed) { Finish(StopReason.MotherMoved); return; }
        if (ShipAccess.SteeringModeActive(Grid)) { Finish(StopReason.SteeringModeActive); return; }
        if (!ShipAccess.DampenersOn(Grid)) { Finish(StopReason.DampenersOff); return; }
        if (!ShipAccess.HasWorkingGyro(miner)) { Finish(StopReason.GyroLost); return; }

        if (Phase != FlightPhase.Undocking) flightSeconds += dt;
        switch (Phase)
        {
            case FlightPhase.Undocking:
                Release(dt);
                break;
            case FlightPhase.Departing:
                Advance(leg.Tick(dt, motherSpeed), BeginTurn);
                if (Phase == FlightPhase.Departing) Status = FlightText.Departing(leg.Along, leg.Length);
                break;
            case FlightPhase.Turning:
                Advance(turn.Tick(dt, motherSpeed), BeginApproach);
                break;
            case FlightPhase.Approaching:
                Advance(leg.Tick(dt, motherSpeed), () => Finish(StopReason.None));
                if (Phase == FlightPhase.Approaching)
                    Status = leg.Slowing ? FlightText.Braking : FlightText.Approaching(leg.Along, leg.Length);
                break;
        }
    }

    private void Advance(StepState state, Action next)
    {
        if (state.Failure != StopReason.None) Finish(state.Failure, state.Detail);
        else if (state.Arrived) next();
    }

    private void Release(double dt)
    {
        var connected = plan.Connector.IsConnected;
        var parked = Grid.HasActiveParkingBrake;
        if (connected || parked)
        {
            freeSeconds = 0;
            if (phaseSeconds > ReleaseTimeout) Finish(connected ? StopReason.DisconnectFailed : StopReason.ParkingBrakeOn);
            return;
        }
        freeSeconds += dt;
        if (freeSeconds < SettleSeconds) return;

        // A ship held to the world gets no thrust.
        if (Grid.Entity.Data.Has<ConnectedToStaticEntity>()) { Finish(StopReason.NoThrust); return; }

        var direction = Vector3.Transform(plan.Axis, ShipAccess.Transform(Grid).Orientation);
        var own = ShipAccess.ShipGrids(Grid);
        if (own.Contains(plan.Mother.Grid))
        {
            // Still listed as one ship: ignore only the miner itself, or docked ships would be invisible to the rays.
            FlightLog.Warn($"{Tag} is still grouped with the mother ship after the disconnect");
            own = new HashSet<CubeGridComponent> { Grid };
        }
        FlightLog.Info($"{Tag} free of the dock, speed={ShipAccess.Velocity(Grid).Length():0.000}; " +
                       $"own grids ignored by the obstacle rays: {own.Count}");
        own.Add(plan.Mother.Grid); // leaving the dock, the mother ship is not an obstacle
        leg = new StraightLeg(Tag, input, new ObstacleCheck(session, Grid, own), plan.Axis, direction,
            MiningScenario.Departure, rockStandOff: null);
        if (!leg.TryBegin()) { Finish(StopReason.NoThrust); return; }
        Enter(FlightPhase.Departing, FlightText.Departing(0, MiningScenario.Departure.Length));
    }

    private void BeginTurn()
    {
        turn = new TurnStep(Tag, input, plan.Nose, target.Position);
        Enter(FlightPhase.Turning, FlightText.Turning);
    }

    private void BeginApproach()
    {
        var path = target.Position - ShipAccess.BoxCentre(Grid);
        var length = path.Length();
        // From here the mother ship counts as an obstacle: only the miner's own grid is ignored.
        leg = new StraightLeg(Tag, input, new ObstacleCheck(session, Grid, new[] { Grid }), plan.Nose,
            Vector3.Normalize((Vector3)path), MiningScenario.Approach(length), MiningScenario.RockStandOff);
        if (!leg.TryBegin()) { Finish(StopReason.NoThrust); return; }
        Enter(FlightPhase.Approaching, FlightText.Approaching(0, length));
    }

    private void Enter(FlightPhase phase, string status)
    {
        Phase = phase;
        Status = status;
        phaseSeconds = 0;
    }

    /// <summary>Log only: the ship's weight against the highest weight that can start at any angle. No limit is applied.</summary>
    private void LogLoad()
    {
        var minSpeed = ShipAccess.MinSpeed(Grid);
        if (minSpeed is not > 0 || !ShipAccess.TryAllThrust(Grid, out var thrust, out var mass))
        {
            FlightLog.Warn($"{Tag} LOAD not readable");
            return;
        }
        var space = CargoStorage.Read(plan.Miner);
        var cargo = space.TotalMass;
        var maxMass = LoadLimits.MaxMassAnyAngle(thrust, minSpeed.Value);
        var safeMass = LoadLimits.SafeShare * maxMass;
        var maxCargo = LoadLimits.MaxCargo(maxMass, mass, cargo);
        FlightLog.Info($"{Tag} LOAD thrust N: forward={thrust.Forward:0} backward={thrust.Backward:0} left={thrust.Left:0} " +
                       $"right={thrust.Right:0} up={thrust.Up:0} down={thrust.Down:0} weakest={thrust.Weakest:0}");
        FlightLog.Info($"{Tag} LOAD mass={mass:0} cargo={cargo:0} shipWeight={mass - cargo:0} " +
                       $"startLimitAnyAngle={maxMass:0} safeMaxMass={safeMass:0} safeMaxCargo={maxCargo:0}" +
                       (mass > maxMass ? " OVER the start limit: may not start at every angle"
                           : mass > safeMass ? " OVER the safe weight" : ""));
        FlightLog.Info($"{Tag} LOAD storageCapacity={space.Capacity:0} storageStored={space.Stored:0} " +
                       $"otherStored={space.OtherStored:0} spaceMaxCargo={space.MaxTotalMass:0} " +
                       $"maxCargo={Math.Min(maxCargo, space.MaxTotalMass):0} " +
                       (space.MaxTotalMass < maxCargo ? "(limited by space)" : "(limited by thrust)"));
    }

    /// <summary>
    /// The single exit. StopReason.None means the flight succeeded. Writes zero input first, so that nothing
    /// that fails afterwards can leave thrust on.
    /// </summary>
    public void Finish(StopReason reason, string detail = null)
    {
        if (!Active) return;
        var released = ReleaseControls(Grid, Tag);
        Phase = reason == StopReason.None ? FlightPhase.Done : FlightPhase.Stopped;
        Status = reason == StopReason.None ? FlightText.Done : FlightText.Stopped(reason, detail);
        FlightLog.Info($"END {Tag}: {Status} (flight {flightSeconds:0.0} s, input released={released}, " +
                       $"input differences={input.Differences})");
    }

    /// <summary>Zero input and dampeners on, each on its own so one failure cannot skip the other.</summary>
    private static bool ReleaseControls(CubeGridComponent grid, string tag)
    {
        var released = false;
        try
        {
            ShipAccess.WriteMovement(grid, Vector3.Zero);
            released = true;
        }
        catch (Exception e)
        {
            FlightLog.Error($"{tag} COULD NOT SET INPUT TO ZERO. Enter the cockpit to stop the ship. {e}");
        }
        try
        {
            ShipAccess.EnsureDampenersOn(grid);
        }
        catch (Exception e)
        {
            FlightLog.Error($"{tag} could not switch dampeners on: {e}");
        }
        return released;
    }
}
