using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Back to the drill start point, tail first: carefully through the collected part, then, lined up as before collecting,
/// fast through the removed part. If it cannot line up or is blocked, slowly (see <see cref="BackWay"/>).
/// </summary>
internal sealed class ReturnState : IFlightState
{
    private enum Part { ToEntry, Turn, Settle, Fast, Slow }

    /// <summary>This close to the depth where collecting began, there is no slow stretch to it.</summary>
    private const double AtEntry = 0.2;
    /// <summary>This close to the end of the planned length, the drill line is finished.</summary>
    private const double LineEnd = 0.5;

    private readonly FlightContext context;
    private Part part;
    private BackWay way;
    private AlignStep align;
    private FastBackLeg fast;
    private double turnSeconds;
    private bool settled;

    public ReturnState(FlightContext context) => this.context = context;

    private DrillRun Run => context.Drill;

    public string Status => FlightText.BackingOut(Math.Max(0, Run.Depth), Run.Plan.Length);

    public StatusLight Light => StatusLights.Return;

    public void Resumed()
    {
        way?.Resumed();
        fast?.Resumed();
    }

    public StateOutcome Enter()
    {
        Run.Drills.Stop();
        // The end of the box with room left in the cargo.
        if (!context.CargoFull && !context.Recalled && Run.Depth >= Run.Plan.Length - LineEnd) Run.LineUsedUp = true;
        KeepResumePoint();
        OreLeft.Log(context, Run, "at return");
        if (IsSidewaysOfTheStart) return LeaveToAlign();
        (double Depth, Vector3 Shift)? entry = Run.CollectEntry;
        if (entry is not { } collect || Run.Depth <= collect.Depth + AtEntry) return StartTurn();
        FlightLog.Info($"{context.Tag} RETURN: from depth={Run.Depth:0.000} to where collecting began, " +
                       $"depth={collect.Depth:0.000}, at most {MiningScenario.ReturnCollectedSpeedCap:0.0} m/s");
        return Back(Part.ToEntry, collect.Depth);
    }

    /// <summary>The next trip goes on from here, unless the line is finished.</summary>
    private void KeepResumePoint()
    {
        if (context.Lines is not { } lines) return;
        lines.Stopped(Run.Depth, Run.LineShift, Run.CollectEntry);
        string kept = lines.Resume is { } point
            ? $"depth={point.Depth:0.000}, collected from depth={point.CollectDepth:0.000}, shift {point.Shift.Length():0.000} m"
            : "none";
        FlightLog.Info($"{context.Tag} RESUMEPOINT at return, depth={Run.Depth:0.000}: {kept}");
    }

    /// <summary>
    /// A loaded flight that was saved in a sideways move to or from a new line: there is no way to back along. The turn
    /// and the move to the save point come next.
    /// </summary>
    private bool IsSidewaysOfTheStart =>
        Math.Abs(Run.Depth) < MiningScenario.SidewaysDepth && Run.OffLine > MiningScenario.SidewaysFrom;

    private StateOutcome LeaveToAlign()
    {
        FlightLog.Info($"{context.Tag} RETURN: beside the drill start, not ahead of it: {Run.DescribeDrift()}");
        return StateOutcome.Completed;
    }

    public StateOutcome Tick(double dt) => part switch
    {
        Part.Turn => TickTurn(dt),
        Part.Fast => TickFast(dt),
        _ => Follow(way.Tick(dt))
    };

    private StateOutcome Back(Part stage, double depth)
    {
        (part, fast, align) = (stage, null, null);
        way = new BackWay(context, depth, centreFirst: false, collectedPart: stage == Part.ToEntry);
        return Follow(way.Begin());
    }

    private StateOutcome Follow(StateOutcome outcome)
    {
        if (outcome.Signal == FlightSignal.Blocked)
        {
            FlightLog.Warn($"{context.Tag} BACK OUT blocked at depth={Run.Depth:0.000}" +
                           (Run.StuckText == null ? "" : $" (before that: {Run.StuckText})"));
            return StateOutcome.Fail(StopReason.BackOutBlocked);
        }
        if (outcome.Signal != FlightSignal.Completed) return outcome;
        return part switch
        {
            // A move off a tight side during the last try would be undone by going back to the old line.
            Part.Settle when way.WasBlocked => SlowHome("blocked while getting onto the line"),
            Part.ToEntry or Part.Settle => StartTurn(),
            _ => outcome
        };
    }

    private StateOutcome StartTurn()
    {
        if (Run.Depth < MiningScenario.FastBackShortest) return SlowHome("the way left is short");
        Run.RestoreEntryLine();
        (part, way, fast) = (Part.Turn, null, null);
        turnSeconds = 0;
        align = new AlignStep(context.Tag, context.Input, Run.Start.Orientation);
        return StateOutcome.Running;
    }

    private StateOutcome TickTurn(double dt)
    {
        turnSeconds += dt;
        StepState step = align.Tick(dt, context.MotherSpeed);
        if (step.Failure is StopReason.TimeLimit or StopReason.TurnFailed or StopReason.OffLine ||
            (!step.Arrived && step.Failure == StopReason.None && turnSeconds >= MiningScenario.LineUpSeconds))
        {
            context.Input.Write(Vector3.Zero);
            return SlowHome($"could not turn straight ({(step.Failure == StopReason.None ? "too long" : step.Failure.ToString())})");
        }
        if (step.Failure != StopReason.None) return StateOutcome.Fail(step.Failure);
        if (!step.Arrived) return StateOutcome.Running;

        double off = Run.OffLine;
        double turned = ShipAccess.AngleDegrees(ShipAccess.GridTransform(context.Grid).Orientation, Run.Start.Orientation);
        FlightLog.Info($"{context.Tag} LINEUP at depth={Run.Depth:0.000}: {Run.DescribeDrift()}");
        if (ReturnRules.Aligned(off, turned)) return StartFast();
        if (settled) return SlowHome("still not lined up");
        settled = true; // one more try: the line is reached while backing
        return Back(Part.Settle, Math.Max(0, Run.Depth - MiningScenario.LineUpBack));
    }

    private StateOutcome StartFast()
    {
        (part, way, align) = (Part.Fast, null, null);
        fast = new FastBackLeg(context);
        return fast.Begin();
    }

    private StateOutcome TickFast(double dt)
    {
        StateOutcome outcome = fast.Tick(dt);
        if (outcome.Signal != FlightSignal.Blocked) return outcome;
        return SlowHome(fast.Why);
    }

    private StateOutcome SlowHome(string why)
    {
        FlightLog.Info($"{context.Tag} RETURN: slowly from depth={Run.Depth:0.000}: {why}");
        return Back(Part.Slow, 0);
    }
}
