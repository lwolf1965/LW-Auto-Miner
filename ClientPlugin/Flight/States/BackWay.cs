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
    private readonly EscapePolicy unblocks = new(MiningScenario.SameSpot, 1, 1, 1, 1, 1); // centre, then 4 wiggles
    private StraightLeg leg, centre;
    private Vector3 centreDirection;
    private Wiggle wiggle;
    private ProgressWatch progress;
    private string ended;

    public BackWay(FlightContext context, double target, bool centreFirst, bool collectedPart = false)
    {
        this.collectedPart = collectedPart;
        this.context = context;
        this.target = target;
        this.centreFirst = centreFirst;
    }

    private DrillRun Run => context.Drill;

    public void Resumed() => (centre ?? leg)?.Resumed();

    public StateOutcome Begin()
    {
        if (!centreFirst || !TryBeginCentre(out StateOutcome outcome)) return BeginBack(Run.Start.Orientation);
        unblocks.Next(-Run.Depth); // the move off the tight side is used up for this spot
        return outcome;
    }

    public bool WasBlocked { get; private set; }

    public StateOutcome Tick(double dt) => wiggle != null ? TickWiggle(dt) : centre != null ? TickCentre(dt) : TickBack(dt);

    private StateOutcome BeginBack(Quaternion heading)
    {
        (leg, centre, wiggle, ended) = (null, null, null, null);
        (Vector3 direction, double distance) = Run.WayTo(target);
        if (distance < ShortestWay) return StateOutcome.Completed;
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
        // A limit that ends the stretch next to the target is no reason to shake the ship.
        return ended == null || Run.Depth <= target + ShortestWay ? StateOutcome.Completed : Unblock();
    }

    private StateOutcome Unblock()
    {
        WasBlocked = true;
        StuckScan.Log(context, $"back blocked ({ended})");
        FlightLog.Info($"{context.Tag} BACK blocked ({ended}) at depth={Run.Depth:0.000}, {Run.DescribeDrift()}; " +
                       $"room: {ClearanceRules.Describe(ClearanceProbe.Look(context.Session, context.Grid, context.Plan.Nose))}");
        while (true)
        {
            int pick = unblocks.Next(-Run.Depth);
            if (pick == EscapePolicy.GoBack)
            {
                FlightLog.Info($"{context.Tag} BACK: every way was tried at this spot");
                return StateOutcome.Raise(FlightSignal.Blocked);
            }
            if (pick == 0)
            {
                if (TryBeginCentre(out StateOutcome outcome)) return outcome;
                continue;
            }
            (leg, centre) = (null, null);
            wiggle = new Wiggle(context, ClearanceRules.WigglePushes(context.Plan.Nose)[pick - 1]);
            wiggle.Begin();
            return StateOutcome.Running;
        }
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
