using Keen.VRage.Core;
using System;
using Keen.VRage.Library.Mathematics;
using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>
/// Flies back along the drill line to a depth, tail first. When blocked or at a limit it tries a move off a tight side,
/// then a wiggle to each side; after each it goes on, holding the rotation it has then. A metre of progress back starts
/// the list again. Completed: depth reached. Blocked: every way was tried at one spot. Through the collected part it
/// may go faster, until it is first blocked.
/// </summary>
internal sealed class BackWay
{
    private const double ShortestWay = 0.2;

    private readonly FlightContext context;
    private readonly double target;
    private readonly bool centreFirst;
    private readonly bool collectedPart;
    private readonly EscapePolicy unblocks = new(MiningScenario.SameSpot, 1, 1, 1, 1, 1, 1, 1); // centre, 4 wiggles, backing with remove, forward with remove
    private const int RemovePick = 5, ForwardPick = 6;
    private const double ForwardMetres = 2;
    private StraightLeg leg, centre, forward;
    private AlignStep roll;
    private double rollSeconds;
    private const double RollDegrees = 12, RollSeconds = 8;
    private Vector3 centreDirection;
    private Wiggle wiggle;
    private ProgressWatch progress;
    private string ended;
    private bool wedgeLogged;

    public BackWay(FlightContext context, double target, bool centreFirst, bool collectedPart = false)
    {
        this.collectedPart = collectedPart;
        this.context = context;
        this.target = target;
        this.centreFirst = centreFirst;
    }

    private DrillRun Run => context.Drill;

    public void Resumed() => (forward ?? centre ?? leg)?.Resumed();

    public StateOutcome Begin()
    {
        if (!centreFirst || !TryBeginCentre(out StateOutcome outcome)) return BeginBack(Run.Start.Orientation);
        unblocks.Next(-Run.Depth); // the move off the tight side is used up for this spot
        return outcome;
    }

    public bool WasBlocked { get; private set; }

    public StateOutcome Tick(double dt) => wiggle != null ? TickWiggle(dt) : roll != null ? TickRoll(dt) : forward != null ? TickForward(dt) : centre != null ? TickCentre(dt) : TickBack(dt);

    private StateOutcome BeginBack(Quaternion heading)
    {
        (leg, centre, wiggle, forward, roll, ended) = (null, null, null, null, null, null);
        (Vector3 direction, double distance) = Run.WayTo(target);
        // Already at the target or past it (a wiggle can slide the ship back too far): a back leg would run the wrong way.
        if (distance < ShortestWay || Run.Depth <= target + ShortestWay) return StateOutcome.Completed;
        leg = context.InRockLeg(-context.Plan.Nose, direction, Profile(distance), contactEndsLeg: true, heading);
        if (!leg.TryBegin()) return StateOutcome.Fail(StopReason.NoThrust);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return StateOutcome.Running;
    }

    private LegProfile Profile(double distance) => collectedPart && !WasBlocked
        ? MiningScenario.ReturnCollected(distance)
        : MiningScenario.BackOut(distance);

    private StateOutcome TickBack(double dt)
    {
        if (leg.EndIfBackBlocked(progress, dt)) ended = $"no progress for {FlightLimits.NoProgressSeconds:0} s";
        StepState step = leg.Tick(dt, context.MotherSpeed);
        if (leg.LimitHit != StopReason.None) ended ??= $"limit {leg.LimitHit}";
        if (!step.Arrived) return StateOutcome.From(step);
        Run.Drills.Stop(); // on only for the last way out of a tight spot
        // A limit that ends the stretch next to the target is no reason to shake the ship.
        return ended == null || Run.Depth <= target + ShortestWay ? StateOutcome.Completed : Unblock();
    }

    private StateOutcome Unblock()
    {
        WasBlocked = true;
        StuckScan.Log(context, $"back blocked ({ended})");
        if (!wedgeLogged) StuckScan.LogAllHits(context, $"back blocked ({ended})");
        wedgeLogged = true;
        FlightLog.Info($"{context.Tag} BACK blocked ({ended}) at depth={Run.Depth:0.000}, {Run.DescribeDrift()}; " +
                       $"room: {ClearanceRules.Describe(ClearanceProbe.Look(context.Session, context.Grid, context.Plan.Nose))}");
        while (true)
        {
            int pick = unblocks.Next(-Run.Depth);
            if (pick == EscapePolicy.GoBack)
            {
                FlightLog.Info($"{context.Tag} BACK: every way was tried at this spot");
                Run.Drills.Stop();
                return StateOutcome.Raise(FlightSignal.Blocked);
            }
            if (pick == 0)
            {
                if (TryBeginCentre(out StateOutcome outcome)) return outcome;
                continue;
            }
            if (pick == RemovePick)
            {
                (leg, centre) = (null, null);
                if (!Run.Drills.TryStart(DrillMode.Remove)) continue;
                FlightLog.Info($"{context.Tag} BACK: backing with the drills removing rock");
                return BeginBack(ShipAccess.GridTransform(context.Grid).Orientation);
            }
            if (pick == ForwardPick)
            {
                if (TryBeginForward()) return StateOutcome.Running;
                continue;
            }
            (leg, centre) = (null, null);
            wiggle = new Wiggle(context, ClearanceRules.WigglePushes(context.Plan.Nose)[pick - 1]);
            wiggle.Begin();
            return StateOutcome.Running;
        }
    }

    /// <summary>Nothing stays against Remove: a little forward cuts room at the nose, then the way back is tried again.</summary>
    private bool TryBeginForward()
    {
        if (!Run.Drills.TryStart(DrillMode.Remove)) return false;
        WorldTransform pose = ShipAccess.GridTransform(context.Grid);
        Vector3 direction = Vector3.Transform(context.Plan.Nose, pose.Orientation);
        FlightLog.Info($"{context.Tag} BACK: forward {ForwardMetres:0.0} m with the drills removing rock, then back");
        StraightLeg stretch = context.InRockLeg(context.Plan.Nose, direction, MiningScenario.BackOut(ForwardMetres), contactEndsLeg: true, pose.Orientation);
        if (!stretch.TryBegin()) return false;
        (leg, centre, wiggle, forward) = (null, null, null, stretch);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return true;
    }

    private StateOutcome TickForward(double dt)
    {
        if (!forward.Braking && progress.Stalled(forward.Along, dt))
            forward.EndHere($"forward with remove is blocked after {forward.Along:0.000} m");
        StepState step = forward.Tick(dt, context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);
        FlightLog.Info($"{context.Tag} BACK: forward ended after {forward.Along:0.000} m; room: " +
                       ClearanceRules.Describe(ClearanceProbe.Look(context.Session, context.Grid, context.Plan.Nose)));
        forward = null;
        Quaternion now = ShipAccess.GridTransform(context.Grid).Orientation;
        roll = new AlignStep(context.Tag, context.Input, Attitude.RollAboutNose(now, context.Plan.Nose, RollDegrees));
        rollSeconds = 0;
        return StateOutcome.Running;
    }

    /// <summary>A small roll with the drills removing, to free the hull; a roll that fails is no reason to stop.</summary>
    private StateOutcome TickRoll(double dt)
    {
        rollSeconds += dt;
        StepState step = roll.Tick(dt, context.MotherSpeed);
        if (!step.Arrived && step.Failure == StopReason.None && rollSeconds < RollSeconds) return StateOutcome.Running;
        FlightLog.Info($"{context.Tag} BACK: roll {RollDegrees:0} deg {(step.Arrived ? "done" : "not finished")} after {rollSeconds:0.0} s, " +
                       "now back with the drills removing rock");
        context.Input.Write(Vector3.Zero);
        return BeginBack(ShipAccess.GridTransform(context.Grid).Orientation);
    }

    private StateOutcome TickWiggle(double dt)
    {
        StateOutcome outcome = wiggle.Tick(dt);
        return outcome.Signal == FlightSignal.Completed ? BeginBack(ShipAccess.GridTransform(context.Grid).Orientation) : outcome;
    }

    /// <summary>False when there is no tight side to move off, or the drill line has moved as far as it may.</summary>
    private bool TryBeginCentre(out StateOutcome outcome)
    {
        outcome = StateOutcome.Running;
        IReadOnlyList<SideRoom> room = ClearanceProbe.Look(context.Session, context.Grid, context.Plan.Nose);
        FlightLog.Info($"{context.Tag} ROOM {ClearanceRules.Describe(room)}");
        if (ClearanceRules.Centre(room) is not { } move)
        {
            FlightLog.Info($"{context.Tag} CENTRE not tried: no tight side with room opposite");
            return false;
        }
        WorldTransform pose = ShipAccess.GridTransform(context.Grid);
        Vector3 direction = Vector3.Transform(move.Axis, pose.Orientation);
        if ((Run.LineShift + direction.Times(move.Metres)).Length() > MiningScenario.LineShiftMax)
        {
            FlightLog.Info($"{context.Tag} CENTRE not tried: the drill line has moved {Run.LineShift.Length():0.000} m already");
            return false;
        }
        FlightLog.Info($"{context.Tag} CENTRE start: {move.Metres:0.000} m {move.Name}");
        StraightLeg stretch = context.InRockLeg(move.Axis, direction, MiningScenario.BackOut(move.Metres), contactEndsLeg: true, pose.Orientation);
        if (!stretch.TryBegin())
        {
            outcome = StateOutcome.Fail(StopReason.NoThrust);
            return true;
        }
        (leg, wiggle, centre, centreDirection) = (null, null, stretch, direction);
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return true;
    }

    private StateOutcome TickCentre(double dt)
    {
        if (!centre.Braking && progress.Stalled(centre.Along, dt))
            centre.EndHere($"the move off the tight side is blocked after {centre.Along:0.000} m");
        StepState step = centre.Tick(dt, context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);

        Run.ShiftLine(centreDirection.Times(Math.Max(0, centre.Along)));
        FlightLog.Info($"{context.Tag} CENTRE end: moved {centre.Along:0.000} m, drill line now {Run.LineShift.Length():0.000} m " +
                       $"from where drilling started; room: " +
                       ClearanceRules.Describe(ClearanceProbe.Look(context.Session, context.Grid, context.Plan.Nose)));
        return BeginBack(ShipAccess.GridTransform(context.Grid).Orientation);
    }
}
