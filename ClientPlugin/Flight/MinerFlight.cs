using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Record;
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
    private double liveSeconds;
    private const double LiveSeconds = 3;
    private bool pilotPause;
    private double pilotSeconds;

    /// <summary>The longest wait for a pilot who has the ship in steering mode: then the flight ends.</summary>
    private const double PilotPauseLimit = 300;
    private StatusLight shownLight;
    private readonly ClearanceLog room = new();
    private readonly PowerMeter power = new();
    private readonly MotherMotion motherMotion = new();

    public MinerFlight(Session session, FlightPlan plan, OreTarget target, ITraffic traffic, OreCount ores)
    {
        context = new FlightContext(session, plan, target, traffic, ores);
        machine = new FlightMachine(Create,
            (from, signal, to) => FlightLog.Info($"{Tag} STATE {from} -> {to} ({signal})"));
    }

    public string Tag => context.Tag;
    public string Key => context.Key;
    /// <summary>The mother ship it started from and returns to.</summary>
    public CubeGridComponent HomeGrid => context.Plan.Mother.Grid;
    public CubeGridComponent Grid => context.Grid;
    public bool Active => endStatus == null;
    public OreTarget Target => context.Target;
    /// <summary>The flight ended because the rays saw no rock on the way to the marker.</summary>
    /// <summary>Why the flight ended; None while it runs or when it ended well.</summary>
    public StopReason EndReason { get; private set; }
    /// <summary>The state the flight was in when it ended, and where the ship was (null when it could not be read).</summary>
    public FlightState EndState { get; private set; }
    public Vector3D? EndPlace { get; private set; }

    public bool FoundNoRock => context.DoneReason == DoneReason.NoRockAtMarker;
    public string Name => context.Plan.Miner.Name;
    public string HomeName => context.Plan.Mother.Name;

    /// <summary>The miners this one waits for; empty when it does not wait.</summary>
    public IReadOnlyList<Blocker> WaitingFor => Active ? context.WaitingFor : Array.Empty<Blocker>();

    /// <summary>The room this flight holds against the others, or null.</summary>
    public Claim Claim()
    {
        if (!Active) return null;
        try
        {
            return context.Routes.For(machine.State);
        }
        catch (Exception e)
        {
            // A lost ship: its own flight ends on its next update. It must not end another one.
            FlightLog.Warn($"{Tag} TRAFFIC the room of this miner cannot be read: {e.Message}");
            return null;
        }
    }
    public string Status => endStatus ??
        (context.WaitingFor.Count > 0 ? FlightText.WaitingFor(context.WaitingFor[0].Name)
            : machine.Status ?? FlightText.Undocking);
    public StatusTone Tone => Active ? StatusLights.ToneOf(machine.Light) : endTone;

    /// <summary>
    /// Whether a Dock press still changes something. Also on the way home: it cancels the next trip.
    /// </summary>
    public bool CanDock => Active && (!context.Recalled || context.ContinuesMining);

    /// <summary>The part of the run in or at the rock: the recorder keeps recording all through it.</summary>
    public bool AtRock => Active && Transitions.IsAtRock(machine.State);

    private IFlightState Create(FlightState state) => state switch
    {
        FlightState.Undock => new UndockState(context),
        FlightState.Depart => new DepartState(context),
        FlightState.Redock => new RedockState(context),
        FlightState.Turn => new TurnState(context),
        FlightState.Approach => new ApproachState(context),
        FlightState.SavePointAlign => new SavePointAlignState(context),
        FlightState.TunnelFlight => new TunnelFlightState(context),
        FlightState.DrillRemove => new DrillRemoveState(context),
        FlightState.DrillCollect => new DrillCollectState(context),
        FlightState.GapTravel => new GapTravelState(context),
        FlightState.Stuck => new StuckState(context),
        FlightState.BackOff => new BackOffState(context),
        FlightState.NoseCircle => new NoseCircleState(context),
        FlightState.ReturnToStart => new ReturnState(context),
        FlightState.NewLine => new NewLineState(context),
        FlightState.Align => new AlignState(context),
        FlightState.FindWayHome => new FindWayHomeState(context),
        FlightState.FlyHome => new FlyHomeState(context),
        FlightState.HomeAlign => new HomeAlignState(context),
        FlightState.LineUp => new LineUpState(context),
        FlightState.Dock => new DockState(context),
        FlightState.WaitUnload => new WaitUnloadState(context),
        _ => throw new InvalidOperationException("no state object for " + state)
    };

    /// <param name="scan">The scan of this update: the first state needs it before the first tick.</param>
    public void Start(ShipScan scan)
    {
        context.Scan = scan;
        FlightPlan plan = context.Plan;
        OreTarget target = context.Target;
        Vector3D centre = ShipAccess.BoxCentre(Grid);
        FlightLog.Info($"{Tag} HOME '{plan.Mother.Name}' miner key={Key}");
        FlightLog.Info($"START {Tag} '{plan.Miner.Name}' ore={target.Ore} source='{target.Source}' marker=({target.Position.X:0.0}, {target.Position.Y:0.0}, " +
                       $"{target.Position.Z:0.0}) distance={Vector3D.Distance(centre, target.Position):0.0} m " +
                       $"departureAxis=ship-{plan.AxisName} nose=ship-{plan.NoseName} dampenersWereOn={ShipAccess.DampenersOn(Grid)}");
        LogShipPoint(plan);
        Cockpit? cockpit = ShipAccess.Cockpit(plan.Miner);
        FlightLog.Info($"{Tag} DRILLSETTING {Config.Current.DrillsOf(plan.Miner.Name)}, levelFlight={plan.Level}; cockpit " +
                       (cockpit is { } seat ? $"'{seat.Name}' front={seat.Front} up={seat.Up}" : "not found"));
        foreach (DrillReach drill in DrillNose.Read(plan.Miner))
            FlightLog.Info($"{Tag} DRILL '{drill.Name}' origin={drill.Origin} toCut={drill.ToCut} cutForward={drill.CutForward}");
        LogLoad();
        LogDrillTypes();
        FlightLog.Info($"{Tag} game thrust cut-off per world axis (MinSpeed) = {ShipAccess.MinSpeed(Grid)?.ToString("0.######") ?? "not found"}");
        ShipAccess.WriteMovement(Grid, Vector3.Zero);
        ShipAccess.EnsureDampenersOn(Grid);
        Follow(machine.Start(FlightState.Undock));
    }

    private void LogShipPoint(FlightPlan plan) =>
        FlightLog.Info($"{Tag} SHIPPOINT {plan.ShipPoint} from the grid origin (grid axes); box centre " +
                       $"{ShipAccess.BoxCentreInGrid(Grid)}; point from the box centre " +
                       $"{plan.ShipPoint - ShipAccess.BoxCentreInGrid(Grid)}");

    /// <summary>
    /// Brings home a miner that a loaded world left outside, from <paramref name="first"/> on, and ends in the dock.
    /// </summary>
    /// <param name="continueMining">After the dock the miner goes on with the next trip (it went home by itself, not by a Dock press).</param>
    public void Resume(SavedFlight saved, FlightState first, SaveMatch match, bool continueMining = false)
    {
        FlightLog.Info($"RESUME {Tag} saved in {saved.State} at {saved.SavedAt:yyyy-MM-dd HH:mm:ss} ({saved.Why}), trip {saved.Trip}, " +
                       $"ore={saved.Target.Ore}; the miner is {match.Metres:0.000} m and {match.Degrees:0.00} deg from the record; " +
                       $"start state {first}, dampenersWereOn={ShipAccess.DampenersOn(Grid)}");
        FlightLog.Info($"{Tag} HOME '{context.Plan.Mother.Name}' miner key={Key}");
        LogShipPoint(context.Plan);
        LogLoad();
        LogDrillTypes();
        ShipAccess.WriteMovement(Grid, Vector3.Zero);
        ShipAccess.EnsureDampenersOn(Grid);
        context.Restore(saved, continueMining);
        if (continueMining)
        {
            if (context.ContinueDrilling(saved, out string why)) first = context.AtLineEnd ? FlightState.ReturnToStart : FlightState.DrillRemove;
            else if (why != null) FlightLog.Info($"{Tag} RESUME drilling does not go on: {why}; the miner goes home");
        }
        FlightLog.Info($"{Tag} RESUME {context.DescribeDocking()}");
        Follow(machine.Start(first));
    }

    /// <summary>
    /// Keeps the flight for a load of the world as it is now. Nothing is kept for a docked miner: it can start. A
    /// failure only warns.
    /// </summary>
    private void Remember(string why, bool live = false)
    {
        try
        {
            if (machine.State is FlightState.WaitUnload or FlightState.Done || context.Home == null ||
                context.Plan.Connector.IsConnected)
            {
                if (!live) FlightLog.Info($"{Tag} SAVE nothing to keep ({why}): docked, state {machine.State}");
                return;
            }
            SavedFlight record = context.Capture(machine.State, why);
            if (live)
            {
                FlightSaveStore.AddLive(record);
                return;
            }
            FlightSaveStore.Add(record);
            FlightLog.Info($"{Tag} SAVE record ({why}): state={record.State} trip={record.Trip} " +
                           $"ship={context.Grid.Entity.DEntity} position=({record.Ship.Position.X:0.000}, " +
                           $"{record.Ship.Position.Y:0.000}, {record.Ship.Position.Z:0.000}) speed={ShipAccess.Velocity(Grid).Length():0.000}" +
                           (context.Drill == null ? "" : $" drillDepth={context.Drill.Depth:0.000}, {context.Drill.DescribeDrift()}"));
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{Tag} SAVE record failed ({why}): {e}");
        }
    }

    /// <summary><paramref name="fresh"/> is a new scan of the world, to see that nothing is lost.</summary>
    public void Tick(double dt, ShipScan fresh)
    {
        if (!Active) return;

        GridInfo miner = fresh.Grids.FirstOrDefault(g => g.Grid == Grid);
        GridInfo mother = fresh.Grids.FirstOrDefault(g => g.Grid == context.Plan.Mother.Grid);
        bool mayMove = Transitions.AllowsMotherMotion(machine.State);
        if (miner == null || mother == null && !Transitions.MayLoseMother(machine.State)) { Finish(StopReason.ShipLost); return; }
        float motherSpeed = mother == null ? 0 : ShipAccess.Velocity(mother.Grid).Length();
        // Waiting in the dock the miner does not fly: the player may use the cockpit or move the mother ship.
        if (machine.State != FlightState.WaitUnload)
        {
            if (ShipAccess.SteeringModeActive(Grid)) { WaitForPilot(dt); return; }
            if (pilotPause && !EndPilotPause()) return;
            StopReason lost = ControlLost(miner);
            if (lost != StopReason.None) { Finish(lost); return; }
            if (machine.State != FlightState.Undock) flightSeconds += dt;
            if (!held && (liveSeconds += dt) >= LiveSeconds)
            {
                liveSeconds = 0;
                Remember("live", live: true);
            }
        }

        double countedSpeed = motherMotion.Counted(motherSpeed, dt, out IgnoredBurst? ignored);
        if (ignored is { } burst)
            FlightLog.Info($"{Tag} MOTHER speed above the limit ignored: for {burst.Seconds:0.000} s, up to {burst.Peak:0.000} m/s, " +
                           $"state {machine.State}");

        context.Miner = miner;
        context.Scan = fresh;
        context.MotherSeen = mother != null;
        context.RealMotherSpeed = countedSpeed;
        context.MotherSpeed = mayMove ? 0 : countedSpeed;
        power.Tick(context, machine.State.ToString(), dt);
        // A connection that is already made counts: then she may move.
        if (!mayMove && countedSpeed > FlightLimits.MaxMotherSpeed &&
            !(machine.State == FlightState.Dock && context.DockedOnMother))
        {
            LoseMother(motherSpeed);
            return;
        }
        if (Transitions.IsAtRock(machine.State)) room.Tick(context, machine.State.ToString(), dt);
        if (Transitions.IsWayHome(machine.State) && context.DockedOnMother)
        {
            FlightLog.Info($"{Tag} DOCK connected to the mother ship by hand in state {machine.State}: docking is done");
            Follow(machine.Interrupt(FlightSignal.DockedByHand));
            return;
        }
        FlightState before = machine.State;
        Follow(machine.Tick(dt));
        NoteWay(before);
        if (Active && machine.State is FlightState.Depart or FlightState.Turn or FlightState.Approach or
            FlightState.GapTravel) context.TrackWay(); // not in NewLine: its side steps are no way to fly back
    }

    /// <summary>The corners of the way out are kept for the way back: where a turn or a drilling starts.</summary>
    private void NoteWay(FlightState before)
    {
        if (!Active || machine.State == before) return;
        if (machine.State is FlightState.Turn or FlightState.Approach or FlightState.NewLine ||
            machine.State == FlightState.DrillRemove && before == FlightState.Approach)
            context.NoteWayPoint($"{before} -> {machine.State}");
    }

    /// <summary>
    /// Why the plugin can no longer fly the miner; None while it can. A pilot in the seat is no reason (Lone 3 Dec):
    /// in survival the player sits in the cockpit to recharge while the miner works. The controls go back to the pilot
    /// when the flight ends.
    /// </summary>
    private StopReason ControlLost(GridInfo miner)
    {
        if (!ShipAccess.DampenersOn(Grid)) return StopReason.DampenersOff;
        return ShipAccess.HasWorkingGyro(miner) ? StopReason.None : StopReason.GyroLost;
    }

    /// <summary>
    /// A pilot who sits in the cockpit puts the ship in steering mode (3 Dec 23:58, M5 stopped in the ore): the flight waits
    /// as in a world save, with the drills off and no input, and goes on when the pilot has gone. After the limit it ends.
    /// </summary>
    private void WaitForPilot(double dt)
    {
        if (!pilotPause)
        {
            pilotPause = true;
            pilotSeconds = 0;
            Remember("pilot steering");
            context.Drill?.Drills.Hold();
            bool released = ReleaseControls(Grid, Tag);
            if (released) context.Input.Write(Vector3.Zero);
            FlightLog.Info($"{Tag} PAUSE pilot has the ship in steering mode, in state {machine.State}, input released={released}");
        }
        pilotSeconds += dt;
        if (pilotSeconds < PilotPauseLimit) return;
        FlightLog.Info($"{Tag} PAUSE over: the pilot kept the ship {pilotSeconds:0} s");
        Finish(StopReason.SteeringModeActive);
    }

    /// <summary>False when the flight ended because the drills would not start again.</summary>
    private bool EndPilotPause()
    {
        pilotPause = false;
        FlightLog.Info($"{Tag} PAUSE ended after {pilotSeconds:0.0} s, in state {machine.State}, " +
                       $"speed={ShipAccess.Velocity(Grid).Length():0.000}");
        if (context.Drill?.Drills.Release() == false) { Finish(StopReason.Error); return false; }
        machine.Resumed();
        return true;
    }

    private void LoseMother(float motherSpeed)
    {
        FlightLog.Info($"{Tag} WAYHOME mother moves at {motherSpeed:0.000} m/s in {machine.State}: back to Find way home");
        Follow(machine.Interrupt(FlightSignal.MotherMoved));
    }

    /// <summary>
    /// The player's Dock: the miner goes home, docks and the flight ends there, with no next trip. The states see the
    /// flag and cut short what they do.
    /// </summary>
    public void Recall()
    {
        if (!CanDock) return;
        // A miner that goes home by itself to go on mining (also while it waits for another miner): Dock cancels the going on.
        if (context.CancelContinuesMining())
        {
            FlightLog.Info($"{Tag} RECALL dock pressed in state {machine.State}: it docks and stays");
            return;
        }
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

    /// <summary>The player has to sort out two miners that wait for each other: they stop where they are.</summary>
    public void StopWaitingFor(Blocker other)
    {
        FlightLog.Info($"{Tag} TRAFFIC waited {MutualWait.MaxSeconds:0} s for {other.Tag}, which waits too; " +
                       $"in state {machine.State}");
        Finish(StopReason.MinersWait, other.Name);
    }

    /// <summary>False when the last status says nothing any more: the miner was taken from the dock.</summary>
    public bool KeepResult => !context.TakenFromDock;

    private void Follow(StateOutcome outcome)
    {
        if (outcome.Failure != StopReason.None) Finish(outcome.Failure, outcome.Detail);
        else if (machine.State == FlightState.Done)
        {
            string stuck = context.Drill?.StuckText;
            // Rock all the way, no ore reached: not a failure. It is home and ready for the next task.
            if (stuck != null && !context.Drill.BlockedInOre) (stuck, context.DoneReason) = (null, DoneReason.NoOreReached);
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
        Remember("world save");
        context.Drill?.Drills.Hold();
        bool released = ReleaseControls(Grid, Tag);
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

    /// <summary>Log only: the cut shapes, drilling speed and conversions of the drill types (a mod can change them).</summary>
    private void LogDrillTypes()
    {
        try
        {
            foreach (DrillFact fact in DrillFacts.Read(context.Plan.Miner))
            {
                if (fact.Warn) FlightLog.Warn($"{Tag} {fact.Text}");
                else FlightLog.Info($"{Tag} {fact.Text}");
            }
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{Tag} DRILLTYPE not readable: {e.Message}");
        }
    }

    /// <summary>Log only: weight against the highest weight that can start at any angle. No limit is applied.</summary>
    private void LogLoad()
    {
        float? minSpeed = ShipAccess.MinSpeed(Grid);
        if (minSpeed is not > 0 || !ShipAccess.TryAllThrust(Grid, out ShipThrust thrust, out double mass))
        {
            FlightLog.Warn($"{Tag} LOAD not readable");
            return;
        }
        CargoSpace space = CargoStorage.Read(context.Plan.Miner);
        double cargo = space.Stored;
        ShipDirection? mayMiss = ShipAccess.MayMiss(Grid);
        double maxMass = LoadLimits.MaxMassAnyAngle(thrust, minSpeed.Value, mayMiss);
        double safeMass = LoadLimits.SafeShare * maxMass;
        double startCargo = LoadLimits.MaxCargo(maxMass, mass, cargo);
        double maxCargo = Math.Min(startCargo, SpareLiftCargo(thrust, mass - cargo));
        FlightLog.Info($"{Tag} LOAD thrust N: forward={thrust.Forward:0} backward={thrust.Backward:0} left={thrust.Left:0} " +
                       $"right={thrust.Right:0} up={thrust.Up:0} down={thrust.Down:0} weakest={thrust.WeakestExcept(mayMiss):0} " +
                       $"air={ShipAccess.AirDensity(Grid):0.000} mayMiss={mayMiss?.ToString() ?? "none"}");
        FlightLog.Info($"{Tag} LOAD mass={mass:0} cargo={cargo:0} shipWeight={mass - cargo:0} " +
                       $"startLimitAnyAngle={maxMass:0} safeMaxMass={safeMass:0} safeMaxCargo={startCargo:0}" +
                       (mass > maxMass ? " OVER the start limit: may not start at every angle"
                           : mass > safeMass ? " OVER the safe weight" : ""));
        FlightLog.Info($"{Tag} LOAD storageCapacity={space.Capacity:0} storageStored={space.Stored:0} " +
                       $"otherStored={space.OtherStored:0} (ship weight, not cargo) " +
                       $"maxCargo={Math.Min(maxCargo, space.Capacity):0} " +
                       (space.Capacity < maxCargo ? "(limited by space)"
                           : maxCargo < startCargo ? "(limited by spare lift)" : "(limited by thrust)"));
    }

    /// <summary>The cargo that keeps the spare lift in gravity, written to the log; no limit in space.</summary>
    private double SpareLiftCargo(in ShipThrust thrust, double shipWeight)
    {
        Vector3 gravity = ShipAccess.GravityInShipAxes(Grid);
        double strength = gravity.Length();
        if (ThrustRules.InSpace(strength)) return double.PositiveInfinity;
        double lift = ThrustRules.Lift(thrust, gravity);
        double cargo = ThrustRules.MaxCargoWithSpare(lift, strength, shipWeight);
        FlightLog.Info($"{Tag} LOAD gravity={strength:0.000} m/s2 inShipAxes={gravity} lift={lift:0} " +
                       $"spareShare={ThrustRules.SpareLiftShare:0.00} spareLiftMaxCargo={cargo:0}");
        return cargo;
    }

    /// <summary>
    /// The single exit; StopReason.None is success. Zero input comes first, so that no later failure can leave thrust
    /// on.
    /// </summary>
    public void Finish(StopReason reason, string detail = null)
    {
        if (!Active) return;
        EndReason = reason;
        EndState = machine.State;
        EndPlace = PlaceNow();
        if (reason == StopReason.WorldClosing && !held) Remember("world closing");
        // A miner that stops outside the dock keeps its dock registration, so that Dock works after a load.
        else if (reason != StopReason.WorldClosing) Remember($"flight ended: {reason}");
        FlightSaveStore.ClearLive(Tag, context.Plan.Mother.Name);
        bool released = ReleaseControls(Grid, Tag);
        context.Drill?.Drills.Stop();
        Ship.Of(context.Miner).Cargo.ReleaseTrip();
        if (reason != StopReason.WorldClosing) AbandonState();
        endStatus = reason switch
        {
            StopReason.None => FlightText.DoneAfter(context.DoneReason),
            StopReason.MinersWait => FlightText.StoppedWaitingFor(detail),
            StopReason.Stuck when detail != null => FlightText.DockedStuck(detail),
            _ => FlightText.Stopped(reason, detail)
        };
        endTone = StatusLights.ToneOf(StatusLights.ForEnd(reason));
        if (reason != StopReason.WorldClosing) ShowLight(StatusLights.ForEnd(reason));
        power.End(Tag);
        FlightLog.Info($"END {Tag}: {Status} (flight {flightSeconds:0.0} s, input released={released}, " +
                       $"input differences={context.Input.Differences})");
    }

    private Vector3D? PlaceNow()
    {
        try
        {
            return FlightContext.GridPoseOf(Grid).Position;
        }
        catch (Exception)
        {
            return null; // a lost ship
        }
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
        bool released = false;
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
