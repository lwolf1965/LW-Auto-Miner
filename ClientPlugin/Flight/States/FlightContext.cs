using System.Linq;
using System.Collections.Generic;
using Keen.VRage.DCS.Accessors;
using System;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>What the states of one flight share.</summary>
internal sealed class FlightContext
{
    public FlightContext(Session session, FlightPlan plan, OreTarget target, ITraffic traffic, OreCount ores)
    {
        Session = session;
        Traffic = traffic;
        Ores = ores;
        Routes = new FlightRoutes(this);
        Plan = plan;
        Target = target;
        Input = new ShipInput(plan.Miner.MinerTag, plan.Miner.Grid);
        Miner = plan.Miner;
        // The miner's own spacing, or the plugin setting.
        LineSettings plugin = LineSettings.Current;
        Settings = plugin with { SpacingPercent = MinerSettings.Spacing(plan.Miner.Name, plugin.SpacingPercent) };
        Ship.HoldPoint(plan.Miner, plan.ShipPoint);
    }

    public Session Session { get; }
    public ITraffic Traffic { get; }
    public OreCount Ores { get; }
    public FlightRoutes Routes { get; }

    private IReadOnlyList<Blocker> waitingFor = [];

    /// <summary>The miners this one waits for now; empty when it does not wait.</summary>
    public IReadOnlyList<Blocker> WaitingFor { get => waitingFor; private set => waitingFor = value; }

    private string shownTraffic;

    /// <summary>Whether no other miner holds a part of the wanted room. If not, <see cref="GetWaitingFor()"/> says who.</summary>
    public bool WayIsClear(Claim wanted, bool holdNear = false)
    {
        List<Claim> others = Traffic.ClaimsExcept(Key).ToList();
        List<Blocker> blockers = TrafficRules.Blockers(wanted, others);
        // On the way home the miner flies on until it is near the room it must not enter, and stops there.
        WaitingFor = holdNear ? TrafficRules.Close(wanted, others, blockers) : blockers;
        string who = string.Join(",", WaitingFor.Select(b => b.Tag));
        // Logged when who is in the way changes, with the distances to all who fly.
        if (who != shownTraffic)
            FlightLog.Info($"{Tag} TRAFFIC {(WaitingFor.Count == 0 ? "the way is clear" : "waits for " + who)}; " +
                           $"flying miners: {Distances(wanted, others)}");
        shownTraffic = who;
        return WaitingFor.Count == 0;
    }

    /// <summary>The state that waited is left or has another reason to stand.</summary>
    public void StopWaiting()
    {
        WaitingFor = Array.Empty<Blocker>();
        shownTraffic = null;
    }

    private static string Distances(Claim wanted, IReadOnlyList<Claim> others) => others.Count == 0
        ? "none"
        : string.Join(", ", others.Select(o => $"{o.Tag} {TrafficRules.Distance(wanted, o):0.0} m " +
                                               $"(needs {wanted.Radius + o.Radius + TrafficRules.Margin:0.0} m)"));
    public FlightPlan Plan { get; private set; }
    public OreTarget Target { get; private set; }
    public ShipInput Input { get; }
    public string Tag => Plan.Miner.MinerTag;
    public string Key => Plan.Miner.Key;

    /// <summary>Why Redock docks again; set by the state that sends the miner there.</summary>
    public RedockCause RedockCause { get; set; }

    private bool? loggedLink;

    /// <summary>The next <see cref="LogHomeLink"/> writes a line whatever the link is.</summary>
    public void ForgetHomeLink() => loggedLink = null;

    /// <summary>The antenna link to the home now. Logged when it changes, to learn how fast it drops.</summary>
    public bool LogHomeLink()
    {
        bool linked = HomeLink.Linked(Session, Grid, Plan.Mother.Grid);
        if (linked == loggedLink) return linked;
        loggedLink = linked;
        // A line for the log must never end a flight.
        GridInfo home = Scan?.Mothers.Select(m => m.Grid).FirstOrDefault(g => g.Grid == Plan.Mother.Grid);
        FlightLog.Info($"{Tag} LINK to home={linked}; home antennas: {HomeLink.Antennas(home)}; " +
                       $"own antennas: {HomeLink.Antennas(Miner)}");
        return linked;
    }
    public CubeGridComponent Grid => Plan.Miner.Grid;

    /// <summary>The miner and the mother ship speed from the newest scan, set before every tick.</summary>
    public GridInfo Miner { get; set; }
    public double MotherSpeed { get; set; }

    /// <summary>
    /// The mother ship as the newest scan has it, for Find way home. <see cref="MotherSpeed"/> reads zero in the states
    /// that allow her to move.
    /// </summary>
    public bool MotherSeen { get; set; }
    public double RealMotherSpeed { get; set; }

    /// <summary>The line settings this flight started with, for all its trips.</summary>
    public LineSettings Settings { get; }

    /// <summary>The player pressed Dock.</summary>
    public bool Recalled
    {
        get => Job == FlightJob.Returning && JobReason == JobReason.Recalled;
        set
        {
            if (value) Return(JobReason.Recalled);
            else if (Recalled) (Job, JobReason) = (FlightJob.Mining, JobReason.None);
        }
    }

    /// <summary>What the miner does now: mines, or goes home. The reason says why it goes home.</summary>
    public FlightJob Job { get; private set; }

    public JobReason JobReason { get; private set; }

    /// <summary>The miner goes home for this reason. The first reason stays when the miner is going home already.</summary>
    public void Return(JobReason reason)
    {
        if (Job == FlightJob.Returning && (reason != JobReason.Recalled || JobReason == JobReason.Recalled)) return;
        (Job, JobReason) = (FlightJob.Returning, reason);
        FlightLog.Info($"{Tag} JOB Returning, reason={reason}");
    }

    public DoneReason DoneReason { get; set; }

    public bool CargoFull { get; set; }

    /// <summary>Someone undocked the miner while it waited to be unloaded.</summary>
    public bool TakenFromDock { get; set; }

    /// <summary>From 1.</summary>
    public int Trip { get; private set; } = 1;

    /// <summary>Where this trip started. Set by Undock.</summary>
    public DockPose Home { get; set; }

    public ShipScan Scan { get; set; }

    /// <summary>Set by the first drilling of a deposit and kept for the next trips to it; null before that.</summary>
    public SavePoint SavePoint { get; private set; }

    /// <summary>The lines of this deposit; there when <see cref="SavePoint"/> is.</summary>
    public LineBook Lines { get; private set; }

    /// <summary>Whether another line may be tried once the current one is used up.</summary>
    public bool CanAddLine => MiningScenario.NewLines && Lines is { CanAdd: true };

    /// <summary>
    /// A line beside the first one becomes the drill line: its start is where the next trips drill from, and a new
    /// drilling begins on it.
    /// </summary>
    public void UseLine(LineCandidate candidate)
    {
        DrillRun old = Drill;
        SavePoint = candidate.Point;
        Lines.Begin(candidate.Place);
        Line = SavePoint.Line;
        RockAhead = null;
        Drill = NewRun(SavePoint, old.Drills, old.Bodies);
    }

    private DrillRun NewRun(SavePoint point, DrillSwitch drills, VoxelBodies bodies) =>
        new(this, point.Plan, new WorldTransform(point.Start.Position, point.Start.Orientation), drills, bodies)
        {
            SideShift = point.Side
        };

    /// <summary>
    /// Sideways moves onto a line, drills off. Rock may be close beside the ship: it is ignored, as in drilling; grids
    /// still end the flight.
    /// </summary>
    /// <param name="across">The way still to go to the line, in world axes.</param>
    public SideLineUp OntoLine(Func<Vector3> across, Quaternion heading, string label) =>
        new(this, Plan.Nose, across,
            (axis, direction, distance) => new StraightLeg(Tag, Input, OwnGridCheck(),
                axis, direction, MiningScenario.LineUp(distance), rockStandOff: null, inRock: true, heading: heading),
            label);

    /// <summary>The empty weight is taken while the cargo is still, before the drills start.</summary>
    private void HoldEmptyWeight()
    {
        ShipCargo cargo = Ship.Of(Miner).Cargo;
        if (cargo.HoldEmptyWeight())
            FlightLog.Info($"{Tag} CARGO empty weight held for this trip: {cargo.HeldEmptyWeight:0} kg");
    }

    public void KeepSavePoint(DrillRun run)
    {
        SavePoint = new SavePoint(run.Plan, new Pose(run.Start.Position, run.Start.Orientation), Line, Target.Position);
        Lines = new LineBook(SavePoint);
        HoldEmptyWeight();
        if (MiningScenario.NewLines) LineSearch.LogFirstCount(this, run);
        FlightLog.Info($"{Tag} SAVEPOINT set: position=({run.Start.Position.X:0.000}, {run.Start.Position.Y:0.000}, " +
                       $"{run.Start.Position.Z:0.000}) orientation={run.Start.Orientation} length={run.Plan.Length:0.00}");
    }

    /// <summary>From where the miner is to the first save point.</summary>
    public Vector3 WayToSavePoint() => WorldMath.Offset(ShipAccess.ShipTransform(Grid).Position, SavePoint.Gate);

    /// <summary>The drilling of a later trip: the plan and the line of a save point, from where it is.</summary>
    public void BeginDrillAtSavePoint(SavePoint point)
    {
        Line = point.Line;
        VoxelBodies bodies = new(Session, Grid);
        bodies.Scan(VoxelBodies.Rays);
        bodies.CastAlong(ShipAccess.BoxCentre(Grid), point.Line, point.Plan.Length + MiningScenario.BodyRayExtra,
            MiningScenario.BodyRaySpread);
        Drill = NewRun(point, new DrillSwitch(Tag, Miner), bodies);
        HoldEmptyWeight();
        CargoLoad load = ShipAccess.ReadCargoLoad(Miner);
        FlightLog.Info($"{Tag} CARGO before drilling: {load.CargoMass:0} kg, max {load.MaxMass?.ToString("0") ?? "unknown"} kg");
        OreLeft.Log(this, Drill, "at drill start");
    }

    /// <summary>Forgets the last trip; the save point stays while the deposit is the same. The miner is docked.</summary>
    public void StartTrip(FlightPlan plan, OreTarget target)
    {
        if ((plan.ShipPoint - Plan.ShipPoint).Length() > MiningScenario.LineUpTolerance)
            FlightLog.Info($"{Tag} SHIPPOINT the drills or the ship box changed, now {plan.ShipPoint}: the point of the " +
                           "first trip is kept, the save point is measured at it");
        Plan = plan with { ShipPoint = Plan.ShipPoint };
        Target = target;
        Trip++;
        (Job, JobReason) = (FlightJob.Mining, JobReason.None);
        (Line, RockAhead, Drill, CargoFull, Home) = (Vector3.Zero, null, null, false, null);
        (wayFrame, Way) = (null, new List<Vector3>()); // the corners of the last trip are no way for this one
        trail.Clear();
        Ship.Of(Miner).Cargo.ReleaseTrip();
        if (SavePoint != null && !SavePoint.Serves(target.Position))
        {
            FlightLog.Info($"{Tag} SAVEPOINT dropped: the marker is {(target.Position - SavePoint.Marker).Length():0.0} m " +
                           "from the one it was set for");
            (SavePoint, Lines) = (null, null);
        }
        FlightLog.Info($"{Tag} TRIP {Trip} ore={target.Ore} source='{target.Source}' " +
                       $"marker=({target.Position.X:0.0}, {target.Position.Y:0.0}, {target.Position.Z:0.0}) " +
                       $"distance={Vector3D.Distance(ShipAccess.BoxCentre(Grid), target.Position):0.0} m");
    }

    /// <summary>The flight as it is now, for the save file; <see cref="Home"/> must be set.</summary>
    public SavedFlight Capture(FlightState state, string why) => new()
    {
        MinerTag = Tag,
        MinerName = Miner.Name,
        MotherName = Plan.Mother.Name,
        MotherId = HomeRegistry.IdOf(Plan.Mother.Grid),
        SavedAt = DateTime.Now,
        Why = why,
        State = state,
        CargoFull = CargoFull,
        Trip = Trip,
        DoneReason = DoneReason,
        Job = Job,
        JobReason = JobReason,
        Ship = SavedPose.From(GridPoseOf(Grid)),
        Dock = SavedDock.From(Home, Plan.AxisName, Plan.Nose, Plan.NoseName, Plan.ShipPoint),
        Target = new SavedTarget(Target.Ore, Target.Name.Label, SavedVector.From(Target.Position),
            SavedVector.From(Target.BoxSize), Target.Source, Target.FromMother),
        Level = Plan.Level,
        // Saved in the axes of the mother ship as she is now, which is what a restored flight takes them in.
        Way = Way.Select(v => SavedVector.From(MotherPose.ToLocal(WayFrame.ToWorld(v)))).ToList(),
        Drill = Drill?.Capture()
    };

    /// <summary>
    /// A saved flight, to bring the miner home: it counts as called home, so it ends in the dock. The dock moves are
    /// logged from now on, not from the start of the trip.
    /// </summary>
    public void Restore(SavedFlight saved, bool continueMining = false)
    {
        Trip = saved.Trip;
        Recalled = true;
        ContinuesMining = continueMining && saved.Job == FlightJob.Mining;
        CargoFull = saved.CargoFull;
        DoneReason = saved.DoneReason;
        Home = saved.Dock.ToDockPose();
        Way = WayTrack.Apart(saved.Way?.Select(v => v.ToVector3()) ?? Enumerable.Empty<Vector3>());
        wayFrame = null; // the mother ship as she is now
        dockedAtStart = Home.Place(MotherPose);
        if (saved.Drill is not { } drill) return;
        Line = drill.Line.ToVector3();
        RockAhead = drill.RockAhead;
        VoxelBodies bodies = new(Session, Grid); // asteroid bodies are found anew in the loaded world
        bodies.Scan(VoxelBodies.Rays);
        bodies.CastAlong(ShipAccess.BoxCentre(Grid), Line, drill.Length, MiningScenario.BodyRaySpread);
        Pose start = drill.Start.ToPose();
        Drill = new DrillRun(this, new DrillPlan(drill.BoxNear, drill.BoxFar, drill.CollectReach, drill.Length),
            new WorldTransform(start.Position, start.Orientation), new DrillSwitch(Tag, Miner), bodies);
        Drill.Restore(drill);
        FlightLog.Info($"{Tag} RESUME drilling restored: depth={Drill.Depth:0.000} of {Drill.Plan.Length:0.0}, " +
                       $"{Drill.DescribeDrift()}; asteroid bodies found: {bodies.Found.Count}");
    }

    private DockedPlace dockedAtStart;

    /// <summary>
    /// A restored flight that went home by itself (not by a Dock press) and was mining when it stopped: in the dock it goes on
    /// with the next trip (M1, 11 Dec: it docked after a stop and the work ended there).
    /// </summary>
    public bool ContinuesMining { get; private set; }

    /// <summary>
    /// The restored drilling is on the first line of its deposit: that line is the save point again, so that a used-up line
    /// is followed by another one as in a flight that was never stopped (M1, 11 Dec: after a load it went home with 7800 ore
    /// cells left). A drilling beside the first line keeps no lines: its first line is not known.
    /// </summary>
    private void RestoreLines()
    {
        if (Drill == null || Drill.IsBesideTheSavePoint) return;
        SavePoint = new SavePoint(Drill.Plan, new Pose(Drill.Start.Position, Drill.Start.Orientation), Line, Target.Position);
        Lines = new LineBook(SavePoint);
        FlightLog.Info($"{Tag} RESUME the first line is the save point again, other lines can follow");
    }

    /// <summary>The restored miner turns back to the drill rotation first (it was in the nose circle), then drills on.</summary>
    public bool StraightenFirst { get; set; }

    /// <summary>The restored miner stands at the end of its line: it flies back to the save point, not on.</summary>
    public bool AtLineEnd { get; private set; }

    /// <summary>
    /// A load left the miner in its tunnel while it drilled: it goes on drilling where it is. True when it does (the flight is no
    /// longer called home); false with <paramref name="why"/> when it cannot, or null when the record was not in a drilling state.
    /// </summary>
    public bool ContinueDrilling(SavedFlight saved, out string why)
    {
        why = null;
        if (!ResumeRules.ContinuesInTunnel(saved.State) || Drill == null || saved.Job != FlightJob.Mining) return false;
        double turned = ShipAccess.AngleDegrees(ShipAccess.GridTransform(Grid).Orientation, Drill.Start.Orientation);
        bool full = saved.CargoFull || ShipAccess.ReadCargoLoad(Miner).Full;
        AtLineEnd = false;
        if (!full && ResumeRules.AtLineEnd(Drill.Depth, Drill.Plan.Length))
        {
            // The line is used up: back to the save point, where the next line begins (the cargo has room).
            AtLineEnd = true;
            Drill.LineUsedUp = true;
            Recalled = false;
            ContinuesMining = false;
            RestoreLines();
            FlightLog.Info($"{Tag} RESUME at the end of the line, depth={Drill.Depth:0.000} of {Drill.Plan.Length:0.0}: " +
                           "back to the save point and a new line");
            return true;
        }
        why = ResumeRules.TunnelProblem(Drill.OffLine, turned, Drill.Depth, Drill.Plan.Length, full);
        if (why != null) return false;
        Recalled = false;
        ContinuesMining = false;
        StraightenFirst = true;
        RestoreLines();
        FlightLog.Info($"{Tag} RESUME in the tunnel at depth={Drill.Depth:0.000} of {Drill.Plan.Length:0.0}, {Drill.DescribeDrift()}: " +
                       "it straightens and drills on");
        return true;
    }

    /// <summary>The player's Dock: the miner docks and stays. False when it did not go on mining anyway.</summary>
    public bool CancelContinuesMining()
    {
        if (!ContinuesMining) return false;
        ContinuesMining = false;
        return true;
    }

    /// <summary>Takes the wish to go on: the flight is no longer called home. False when there was none.</summary>
    public bool TakeContinuesMining()
    {
        if (!ContinuesMining) return false;
        ContinuesMining = false;
        Recalled = false;
        FlightLog.Info($"{Tag} HOME docked after a stop: the work goes on");
        return true;
    }

    /// <summary>
    /// Where the mother ship stood when the trip began: the axes of the corners of the way out. The rock does not move
    /// with her, so the corners stay where the miner flew when she moves away. Null until the trip begins.
    /// </summary>
    private Pose? wayFrame;

    private Pose WayFrame => wayFrame ?? MotherPose;

    /// <summary>The corners of the way out, the middle of the ship box in the axes of <see cref="WayFrame"/>, oldest first.</summary>
    public List<Vector3> Way { get; private set; } = new();

    /// <summary>The way home through saved corners, set by Find way home when the straight way is blocked.</summary>
    public Vector3D[] WayRoute { get; set; }

    private const double WayPointSpacing = 8;
    private const int WayPointsKept = 30;
    /// <summary>A way that leaves the straight line by more than this gets a corner (a detour, a drift).</summary>
    private const double WayBendMetres = 2;
    private const double TrailStepMetres = 1;
    private const int TrailKept = 400;
    private const double BendMinFromLast = 4;
    private readonly List<Vector3> trail = new();

    /// <summary>Keeps the place where the ship is now as a corner of the way out; not twice at one place.</summary>
    public void NoteWayPoint(string why)
    {
        Vector3 local = WayFrame.ToLocal(ShipAccess.BoxCentre(Grid));
        if (Way.Count > 0 && (Way[^1] - local).Length() < WayPointSpacing) return;
        Way.Add(local);
        trail.Clear();
        WayTrack.Thin(Way, WayPointsKept);
        FlightLog.Info($"{Tag} WAYPOINT {Way.Count} ({why}) in the axes of the mother ship at the start ({local.X:0.0}, {local.Y:0.0}, {local.Z:0.0})");
    }

    /// <summary>
    /// Follows the way between two corners and keeps a corner where it bends away from the straight line, so the way back
    /// does not fly straight through what the miner went around. Straight flying adds nothing.
    /// </summary>
    public void TrackWay()
    {
        if (Way.Count == 0) return;
        Vector3 local = WayFrame.ToLocal(ShipAccess.BoxCentre(Grid));
        if (trail.Count > 0 && (trail[^1] - local).Length() < TrailStepMetres) return;
        trail.Add(local);
        if (trail.Count > TrailKept) trail.RemoveAt(0);
        int bend = WayTrack.Bend(Way[^1], trail, local, WayBendMetres);
        if (bend < 0) return;
        Vector3 corner = trail[bend];
        trail.RemoveRange(0, bend + 1);
        if ((Way[^1] - corner).Length() < BendMinFromLast) return;
        Way.Add(corner);
        WayTrack.Thin(Way, WayPointsKept);
        FlightLog.Info($"{Tag} WAYPOINT {Way.Count} (bend) in the axes of the mother ship at the start ({corner.X:0.0}, {corner.Y:0.0}, {corner.Z:0.0})");
    }

    /// <summary>The way out as it is known now: the corners from the dock to the miner's place, in the world.</summary>
    public void ReplaceWay(IReadOnlyList<Vector3D> dockToMiner)
    {
        Pose frame = WayFrame;
        Way = dockToMiner.Select(place => frame.ToLocal(place)).ToList();
        trail.Clear();
        WayTrack.Thin(Way, WayPointsKept);
    }

    /// <summary>The saved corners as world places, newest first: the order of the way back.</summary>
    public Vector3D[] WayBack()
    {
        Pose frame = WayFrame;
        Vector3D[] back = new Vector3D[Way.Count];
        for (int i = 0; i < back.Length; i++) back[i] = frame.ToWorld(Way[Way.Count - 1 - i]);
        return back;
    }

    private Pose MotherPose => GridPoseOf(Plan.Mother.Grid);

    public static Pose GridPoseOf(CubeGridComponent grid)
    {
        WorldTransform transform = ShipAccess.GridTransform(grid);
        return new Pose(transform.Position, transform.Orientation);
    }

    public void RememberHome()
    {
        wayFrame = MotherPose;
        Home = DockPose.Capture(MotherPose, GridPoseOf(Grid).At(Plan.ShipPoint), PivotNow(), Plan.Axis,
            ShipAccess.BoxCentreInGrid(Grid) - Plan.ShipPoint);
        dockedAtStart = Home.Place(MotherPose);
    }

    /// <summary>
    /// Keeps the dock registration (the dock in the mother ship's frame, the connector, the axes) with the miner's tag and
    /// name, in the saved-flights file. The newest record of a miner is what Dock uses when no record fits where the
    /// miner is. Never fails.
    /// </summary>
    public void Register() => FlightSaveStore.Add(Capture(FlightState.Undock, "registration at undock"));

    /// <summary>For the log: how far the dock has moved and turned with the mother ship since the trip started.</summary>
    public string DescribeHomeMove()
    {
        (double metres, double degrees) = HomeMoved();
        return $"dock moved {metres:0.00} m and turned {degrees:0.00} deg since the start";
    }

    /// <summary>How far the dock moved and how much it turned since the trip began.</summary>
    public (double Metres, double Degrees) HomeMoved()
    {
        DockedPlace place = HomePlace();
        return ((place.Pivot - dockedAtStart.Pivot).Length(),
            ShipAccess.AngleDegrees(place.Orientation, dockedAtStart.Orientation));
    }

    public DockedPlace HomePlace() => Home.Place(MotherPose);

    /// <summary>The end of the way out of the dock, for the middle of the ship box.</summary>
    public Vector3D HomePoint() => Home.BoxCentreOut(MotherPose, MiningScenario.Departure.Length);

    public Vector3D PivotNow() => Plan.Connector.WorldSpacePivotTransform.Position;

    public bool DockedOnMother =>
        Plan.Connector.IsConnected &&
        Plan.Connector.GetConnectedRoot()?.TryGet<CubeGridComponent>() == Plan.Mother.Grid;

    /// <summary>On the way into the dock the mother ship is not an obstacle.</summary>
    public ObstacleCheck DockCheck() => new(Session, Grid, new[] { Grid, Plan.Mother.Grid });

    public string DescribeDocking()
    {
        DockedPlace place = HomePlace();
        Vector3D pivot = PivotNow();
        return $"connector {(pivot - place.Pivot).Length():0.000} m from its docked point " +
               $"({DockPose.Across(pivot, place).Length():0.000} m across), turned " +
               $"{ShipAccess.AngleDegrees(ShipAccess.GridTransform(Grid).Orientation, place.Orientation):0.00} deg from the docked rotation, " +
               $"speed={ShipAccess.Velocity(Grid).Length():0.000}, parkingBrake={Grid.HasActiveParkingBrake}{DescribeMagnet()}";
    }

    /// <summary>Log only: the docking values and what is joined to the miner, to find what holds a ship.</summary>
    public void LogHolds(string when)
    {
        FlightLog.Info($"{Tag} {when}. {DescribeDocking()}");
        try
        {
            foreach (string line in ShipHolds.Describe(Session, Grid)) FlightLog.Info($"{Tag} {when} JOINTS {line}");
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{Tag} {when} JOINTS not readable: {e.Message}");
        }
    }

    private MechanicalBlockCounterpartAlignmentComponent Alignment =>
        Plan.ConnectorBlock.TryGet<MechanicalBlockCounterpartAlignmentComponent>();

    private string DescribeMagnet() =>
        Alignment is { } alignment ? $", connector pull status={alignment.CurrentStatus}" : "";

    /// <summary>False if the connector has no pull.</summary>
    public bool Magnet(bool on)
    {
        if (Alignment is not { } alignment) return false;
        if (on) alignment.RequestStartAligning();
        else alignment.RequestStopAligning();
        return true;
    }
    /// <summary>World direction of the approach; drilling and going back follow it. Set by Approach.</summary>
    public Vector3 Line { get; set; }

    /// <summary>How far the nearest rock seen was beyond the approach's end, or null. Set by Approach.</summary>
    public double? RockAhead { get; set; }

    /// <summary>The drilling of this flight, from the first time Drill is entered.</summary>
    public DrillRun Drill { get; set; }

    /// <summary>The rays ignore the miner's own grid only: the mother ship and every other grid is an obstacle.</summary>
    public ObstacleCheck OwnGridCheck() => new(Session, Grid, new[] { Grid });

    /// <summary>Metres to the nearest rock on the four sides of the miner (rays), <see cref="double.MaxValue"/> if none; 0 if unreadable.</summary>
    public double SideRoomMetres()
    {
        try
        {
            double least = double.MaxValue;
            foreach (SideRoom side in ClearanceProbe.Look(Session, Grid, Plan.Nose))
                if (side.Metres is { } metres) least = Math.Min(least, metres);
            return least;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    public ObstacleCheck DrillPathCheck() => OwnGridCheck();

    /// <summary>
    /// What the rays see along a move of <paramref name="way"/> (world axes), from the faces that lead on that move: the
    /// same ones the flight itself looks from.
    /// </summary>
    public Sighting LookAlong(Vector3 way) =>
        OwnGridCheck().Find(PlaceMove.AxisFor(this, way), Vector3.Normalize(way), way.Length());

    public RockInPath RockInDrillPath() => new(Grid, Drill.Bodies.Found, DrillPathCheck());

    /// <summary>
    /// A stretch in rock: rock does not count. Without a <paramref name="heading"/> the drill start rotation is held.
    /// </summary>
    public StraightLeg InRockLeg(Vector3 axis, Vector3 direction, LegProfile profile, bool contactEndsLeg = false,
        Quaternion? heading = null) =>
        new(Tag, Input, OwnGridCheck(), axis, direction, profile,
            rockStandOff: null, inRock: true, heading: heading ?? Drill.Start.Orientation)
        { ContactEndsLeg = contactEndsLeg, SideRoom = SideRoomMetres };
}
