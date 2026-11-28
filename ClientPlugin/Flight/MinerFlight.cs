using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One run of the <see cref="MiningScenario"/>. The states of a <see cref="FlightMachine"/> do the work on the server
/// update thread; this class starts the run, makes the checks that hold in every state and ends it. Every way out goes
/// through <see cref="Finish"/>.
/// </summary>
internal sealed class MinerFlight
{
    private readonly FlightContext context;
    private readonly FlightMachine machine;
    private double flightSeconds;
    private string endStatus;
    private StatusTone endTone;
    private bool held;
    private StatusLight shownLight;
    private readonly ClearanceLog room = new();

    public MinerFlight(Session session, FlightPlan plan, OreTarget target)
    {
        context = new FlightContext(session, plan, target);
        machine = new FlightMachine(Create,
            (from, signal, to) => FlightLog.Info($"{Tag} STATE {from} -> {to} ({signal})"));
    }

    public string Tag => context.Tag;
    public CubeGridComponent Grid => context.Grid;
    public bool Active => endStatus == null;
    public OreName Ore => context.Target.Name;
    public string Status => endStatus ?? machine.Status ?? FlightText.Undocking;
    public StatusTone Tone => Active ? StatusLights.ToneOf(machine.Light) : endTone;

    /// <summary>
    /// Whether a Dock press still changes something. Also on the way home: it cancels the next trip.
    /// </summary>
    public bool CanDock => Active && !context.Recalled;

    /// <summary>The part of the run in or at the rock: the recorder keeps recording all through it.</summary>
    public bool AtRock => Active && Transitions.IsAtRock(machine.State);

    private IFlightState Create(FlightState state) => state switch
    {
        FlightState.Undock => new UndockState(context),
        FlightState.Depart => new DepartState(context),
        FlightState.Turn => new TurnState(context),
        FlightState.Approach => new ApproachState(context),
        FlightState.DrillRemove => new DrillRemoveState(context),
        FlightState.DrillCollect => new DrillCollectState(context),
        FlightState.GapTravel => new GapTravelState(context),
        FlightState.Stuck => new StuckState(context),
        FlightState.BackOff => new BackOffState(context),
        FlightState.NoseCircle => new NoseCircleState(context),
        FlightState.ReturnToStart => new ReturnState(context),
        FlightState.Align => new AlignState(context),
        FlightState.FindWayHome => new FindWayHomeState(context),
        FlightState.HomeTurn => new HomeTurnState(context),
        FlightState.FlyHome => new FlyHomeState(context),
        FlightState.HomeAlign => new HomeAlignState(context),
        FlightState.LineUp => new LineUpState(context),
        FlightState.Dock => new DockState(context),
        FlightState.WaitUnload => new WaitUnloadState(context),
        _ => throw new InvalidOperationException("no state object for " + state)
    };

    public void Start()
    {
        var plan = context.Plan;
        var target = context.Target;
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
        Follow(machine.Start(FlightState.Undock));
    }

    /// <summary><paramref name="fresh"/> is a new scan of the world, to see that nothing is lost.</summary>
    public void Tick(double dt, ShipScan fresh)
    {
        if (!Active) return;

        var miner = fresh.Grids.FirstOrDefault(g => g.Grid == Grid);
        var mother = fresh.Grids.FirstOrDefault(g => g.Grid == context.Plan.Mother.Grid);
        var mayMove = Transitions.AllowsMotherMotion(machine.State);
        if (miner == null || mother == null && !Transitions.MayLoseMother(machine.State)) { Finish(StopReason.ShipLost); return; }
        var motherSpeed = mother == null ? 0 : ShipAccess.Velocity(mother.Grid).Length();
        // Waiting in the dock the miner does not fly: the player may use the cockpit or move the mother ship.
        if (machine.State != FlightState.WaitUnload)
        {
            if (ShipAccess.HasPilot(miner)) { Finish(StopReason.PilotInCockpit); return; }
            if (ShipAccess.SteeringModeActive(Grid)) { Finish(StopReason.SteeringModeActive); return; }
            if (!ShipAccess.DampenersOn(Grid)) { Finish(StopReason.DampenersOff); return; }
            if (!ShipAccess.HasWorkingGyro(miner)) { Finish(StopReason.GyroLost); return; }
            if (machine.State != FlightState.Undock) flightSeconds += dt;
        }

        context.Miner = miner;
        context.Scan = fresh;
        context.MotherSeen = mother != null;
        context.RealMotherSpeed = motherSpeed;
        context.MotherSpeed = mayMove ? 0 : motherSpeed;
        // A connection that is already made counts: then she may move.
        if (!mayMove && motherSpeed > FlightLimits.MaxMotherSpeed &&
            !(machine.State == FlightState.Dock && context.DockedOnMother))
        {
            FlightLog.Info($"{Tag} WAYHOME mother moves at {motherSpeed:0.000} m/s in {machine.State}: back to Find way home");
            Follow(machine.Interrupt(FlightSignal.MotherMoved));
            return;
        }
        if (Transitions.IsAtRock(machine.State)) room.Tick(context, machine.State.ToString(), dt);
        Follow(machine.Tick(dt));
    }

    /// <summary>
    /// The player's Dock: the miner goes home, docks and the flight ends there, with no next trip. The states see the
    /// flag and cut short what they do.
    /// </summary>
    public void Recall()
    {
        if (!CanDock) return;
        context.Recalled = true;
        FlightLog.Info($"{Tag} RECALL dock pressed in state {machine.State}: going home");
    }

    /// <summary>
    /// The player's Stop: the flight ends at once and the miner stays where it is. The emergency stop key does the same
    /// to every flight.
    /// </summary>
    public void Stop()
    {
        if (!Active) return;
        FlightLog.Info($"{Tag} STOP pressed in state {machine.State}");
        Finish(StopReason.StopButton);
    }

    /// <summary>False when the last status says nothing any more: the miner was taken from the dock.</summary>
    public bool KeepResult => !context.TakenFromDock;

    private void Follow(StateOutcome outcome)
    {
        if (outcome.Failure != StopReason.None) Finish(outcome.Failure, outcome.Detail);
        else if (machine.State == FlightState.Done)
        {
            var stuck = context.Drill?.StuckText;
            Finish(stuck != null ? StopReason.Stuck : StopReason.None, stuck);
        }
        else ShowLight(machine.Light); // after the states settled, so one that is over at once never shows
    }

    /// <summary>Written only when the look changes.</summary>
    private void ShowLight(StatusLight look)
    {
        if (look == null || look == shownLight) return;
        shownLight = look;
        StatusLightBlocks.Show(Tag, context.Miner, look);
    }

    /// <summary>
    /// The world is saving: drills off, no input, dampeners hold. The flight keeps its state until <see
    /// cref="Continue"/>. Safe on every update.
    /// </summary>
    public void Hold()
    {
        if (!Active || held) return;
        held = true;
        context.Drill?.Drills.Hold();
        var released = ReleaseControls(Grid, Tag);
        if (released) context.Input.Write(Vector3.Zero); // so the zero is not counted as a change by something else
        FlightLog.Info($"{Tag} HOLD world is saving, in state {machine.State}, input released={released}");
    }

    public void Continue()
    {
        if (!Active || !held) return;
        held = false;
        FlightLog.Info($"{Tag} CONTINUE after the world save, in state {machine.State}, " +
                       $"speed={ShipAccess.Velocity(Grid).Length():0.000}");
        if (context.Drill?.Drills.Release() == false) { Finish(StopReason.Error); return; }
        machine.Resumed();
    }

    /// <summary>Log only: weight against the highest weight that can start at any angle. No limit is applied.</summary>
    private void LogLoad()
    {
        var minSpeed = ShipAccess.MinSpeed(Grid);
        if (minSpeed is not > 0 || !ShipAccess.TryAllThrust(Grid, out var thrust, out var mass))
        {
            FlightLog.Warn($"{Tag} LOAD not readable");
            return;
        }
        var space = CargoStorage.Read(context.Plan.Miner);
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
    /// The single exit; StopReason.None is success. Zero input comes first, so that no later failure can leave thrust
    /// on.
    /// </summary>
    public void Finish(StopReason reason, string detail = null)
    {
        if (!Active) return;
        var released = ReleaseControls(Grid, Tag);
        context.Drill?.Drills.Stop();
        if (reason != StopReason.WorldClosing) AbandonState();
        endStatus = reason == StopReason.None ? FlightText.DoneAfter(context.DoneReason) : FlightText.Stopped(reason, detail);
        endTone = StatusLights.ToneOf(StatusLights.ForEnd(reason));
        if (reason != StopReason.WorldClosing) ShowLight(StatusLights.ForEnd(reason));
        FlightLog.Info($"END {Tag}: {Status} (flight {flightSeconds:0.0} s, input released={released}, " +
                       $"input differences={context.Input.Differences})");
    }

    /// <summary>Undoes what the state would leave on, as the connector pull of a docking that is not done.</summary>
    private void AbandonState()
    {
        try
        {
            machine.Abandon();
        }
        catch (Exception e)
        {
            FlightLog.Error($"{Tag} could not undo state {machine.State}: {e}");
        }
    }

    /// <summary>Each step on its own, so one failure cannot skip the other.</summary>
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
