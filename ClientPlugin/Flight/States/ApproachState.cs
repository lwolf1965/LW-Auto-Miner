using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Nose first. First trip: towards the ore marker, to a stop before the rock. Later trips: to the save point.
/// </summary>
internal sealed class ApproachState : IFlightState
{
    private readonly FlightContext context;
    private StraightLeg leg;
    private DetourFlight detour;
    private double length;

    /// <summary>
    /// A push on the way (a stone the rays did not see, 6 Dec: M5 hit one on top at 167 m and the flight ended): back off along
    /// the line, then try again on a line moved away from the push.
    /// </summary>
    private const int MaxRecoveries = 2;
    private const float BackOffMetres = 6, ShiftMetres = 3;
    private PlaceMove recovery;
    private int recoveries;
    private Vector3 shift;
    private Vector3D legStart;

    /// <summary>
    /// The way round the mother ship ended at rock (M5, 11 Dec: the shortest way went up into an asteroid and the flight
    /// stopped, with the other side of the ship free): the ship comes to rest, then the next way is planned from there.
    /// </summary>
    private const int MaxDetourTries = 2;
    private const double RestSpeed = 0.05, RestWait = 20;
    private readonly List<Vector3D> blockedWaypoints = new();
    private StepState detourFailure;
    private double resting;
    private bool waitingToRest;

    public ApproachState(FlightContext context) => this.context = context;

    public string Status => detour != null ? FlightText.Travelling(detour.Along, detour.Length)
        : leg is { Slowing: true } ? FlightText.Braking : FlightText.Travelling(leg?.Along ?? 0, length);

    public StatusLight Light => StatusLights.Approach;

    public void Resumed()
    {
        recovery?.Resumed();
        detour?.Resumed();
        leg?.Resumed();
    }

    public StateOutcome Enter()
    {
        // Straight over open space: if the way crosses the mother ship, go around her first. Later trips too: she may have
        // moved since the last one (M1, 11 Dec: the second trip flew 377 m straight to the save point and met her after 12 m).
        if (!context.Plan.Level)
            detour = MotherDetour.Plan(context, DetourGoal(), context.SavePoint == null ? "out" : "out to the save point");
        return detour != null ? StateOutcome.Running : BeginLeg();
    }

    /// <summary>Where the flight is going: the ore marker on the first trip, the save point on later ones.</summary>
    private Vector3D DetourGoal() => context.SavePoint == null
        ? context.Target.Position
        : ShipAccess.BoxCentre(context.Grid) + (Vector3D)context.WayToSavePoint();

    private StateOutcome BeginLeg()
    {
        Vector3 path = context.SavePoint == null
            ? WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), context.Target.Position) + shift
            : context.WayToSavePoint();
        legStart = ShipAccess.BoxCentre(context.Grid);
        length = path.Length();
        context.Line = Vector3.Normalize(path);
        if (context.Plan.Level)
        {
            // Drills down: the ship is above the goal, and goes straight down. The drilling follows this line.
            context.Line = -LevelTravel.Up(context);
            length = Vector3.Dot(path, context.Line);
            FlightLog.Info($"{context.Tag} LEVEL down: {length:0.0} m, goal {LevelRoute.Across(path, context.Line).Length():0.00} m " +
                           "off the vertical");
        }
        if (context.SavePoint != null)
            FlightLog.Info($"{context.Tag} SAVEPOINT approach: {length:0.0} m to the save point");
        // From here the mother ship counts as an obstacle: only the miner's own grid is ignored.
        leg = new StraightLeg(context.Tag, context.Input,
            context.OwnGridCheck(), context.Plan.Nose,
            context.Line, MiningScenario.Approach(length),
            context.SavePoint == null ? MiningScenario.RockStandOff : null);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        if (waitingToRest) return WaitToRest(dt);
        if (detour != null)
        {
            if (context.Recalled) detour.EndHere("dock button");
            StepState around = detour.Tick(dt);
            if (around.Failure == StopReason.Obstacle && !context.Recalled && blockedWaypoints.Count < MaxDetourTries)
                return DetourBlocked(around);
            if (around.Failure != StopReason.None) return StateOutcome.From(around);
            if (!around.Arrived) return StateOutcome.Running;
            detour = null;
            if (context.Recalled) return StateOutcome.Raise(FlightSignal.Recall);
            return BeginLeg();
        }
        if (recovery != null) return BackOff(dt);
        if (context.Recalled) leg.EndHere("dock button");
        StepState step = leg.Tick(dt, context.MotherSpeed);
        if (step.Failure != StopReason.None && FlightMath.IsContactLimit(step.Failure) && recoveries < MaxRecoveries &&
            !context.Recalled && !context.Plan.Level)
            return Recover(step.Failure);
        if (!step.Arrived) return StateOutcome.From(step);
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.Recall);
        if (context.SavePoint != null) return StateOutcome.Raise(FlightSignal.AtSavePoint);
        context.RockAhead = leg.RockAhead;
        if (context.RockAhead != null) return StateOutcome.Completed;
        FlightLog.Info($"{context.Tag} DRILL not started: the rays saw no rock on the way to the marker");
        context.DoneReason = DoneReason.NoRockAtMarker;
        return StateOutcome.Raise(FlightSignal.NoRock);
    }

    private StateOutcome DetourBlocked(StepState failure)
    {
        blockedWaypoints.Add(detour.Current);
        FlightLog.Info($"{context.Tag} DETOUR blocked at {detour.Along:0.0} of {detour.Length:0.0} m: waits until the ship stands, " +
                       $"then the next way round (try {blockedWaypoints.Count} of {MaxDetourTries})");
        (detourFailure, waitingToRest, resting) = (failure, true, 0);
        context.Input.WriteMoveAndTurn(Vector3.Zero, Vector3.Zero);
        return StateOutcome.Running;
    }

    private StateOutcome WaitToRest(double dt)
    {
        resting += dt;
        context.Input.WriteMoveAndTurn(Vector3.Zero, Vector3.Zero);
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.Recall);
        if (ShipAccess.Velocity(context.Grid).Length() > RestSpeed && resting < RestWait) return StateOutcome.Running;
        waitingToRest = false;
        detour = MotherDetour.Plan(context, DetourGoal(), "out, other way", blockedWaypoints);
        if (detour == null)
        {
            FlightLog.Warn($"{context.Tag} DETOUR no other way round the mother ship is free of the first one that was blocked");
            return StateOutcome.From(detourFailure);
        }
        return StateOutcome.Running;
    }

    private StateOutcome Recover(StopReason why)
    {
        recoveries++;
        Quaternion heading = ShipAccess.GridTransform(context.Grid).Orientation;
        Vector3 moved = WorldMath.Offset(legStart, ShipAccess.BoxCentre(context.Grid));
        Vector3 side = moved - context.Line * Vector3.Dot(moved, context.Line);
        // The push moved the ship away from what it hit; the next line goes further that way.
        Vector3 away = side.Length() > 0.1f ? Vector3.Normalize(side) : Vector3.Transform(Vector3.UnitY, heading);
        shift += away * ShiftMetres;
        FlightLog.Info($"{context.Tag} APPROACH push ({why}) after {leg.Along:0.0} m, pushed {side.Length():0.00} m off the line: " +
                       $"back {BackOffMetres:0} m, then a line {shift.Length():0.0} m to the side (try {recoveries} of {MaxRecoveries})");
        recovery = new PlaceMove(context, -context.Line * BackOffMetres, heading, "approach back off");
        return recovery.TryBegin() ? StateOutcome.Running : AfterBackOff();
    }

    private StateOutcome BackOff(double dt)
    {
        StepState step = recovery.Tick(dt);
        if (!step.Arrived && step.Failure == StopReason.None) return StateOutcome.Running;
        return AfterBackOff();
    }

    private StateOutcome AfterBackOff()
    {
        recovery = null;
        return BeginLeg();
    }
}
