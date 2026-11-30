using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One straight leg on the drill line with the drills off, to a stop before the next rock. When something holds the ship
/// it gives <see cref="FlightSignal.Blocked"/>; the Dock button ends the leg and gives <see cref="FlightSignal.NoRock"/>,
/// which leads back.
/// </summary>
internal abstract class LineTravelState : IFlightState
{
    protected const double ArrivedDistance = 0.2;

    private StraightLeg leg;
    private ProgressWatch progress;
    private double startDepth;
    private readonly BodyRescan bodySearch = new();

    protected LineTravelState(FlightContext context) => Context = context;

    protected FlightContext Context { get; }

    protected DrillRun Run => Context.Drill;

    /// <summary>The depth that the status text counts towards.</summary>
    protected abstract double PlannedLength { get; }

    /// <summary>How the log names a stall.</summary>
    protected abstract string StallName { get; }

    public string Status => leg is { Slowing: true } ? FlightText.Braking
        : FlightText.Travelling(startDepth + (leg?.Along ?? 0), PlannedLength);

    public StatusLight Light => StatusLights.Travel;

    public void Resumed() => leg?.Resumed();

    public abstract StateOutcome Enter();

    /// <summary>The leg ended by itself, not by the Dock button.</summary>
    protected abstract StateOutcome Arrived(StraightLeg ended);

    /// <summary>The way along the drill line from here to its end; false when there is too little left.</summary>
    protected bool LineLeft(out Vector3 direction, out double distance) =>
        WayAhead(Run.Plan.Length, out direction, out distance);

    /// <summary>The way along the drill line from here to a depth; false when there is too little left.</summary>
    protected bool WayAhead(double depth, out Vector3 direction, out double distance)
    {
        startDepth = Run.Depth;
        (direction, distance) = Run.WayTo(depth);
        return distance >= ArrivedDistance && startDepth < depth;
    }

    protected double StartDepth => startDepth;

    /// <summary>Nothing more to drill on this line: the miner goes back.</summary>
    protected StateOutcome GiveUpLine(string message)
    {
        Run.LineUsedUp = true;
        FlightLog.Info($"{Context.Tag} {message}");
        return StateOutcome.Raise(FlightSignal.NoRock);
    }

    protected StateOutcome Fly(StraightLeg next)
    {
        leg = next;
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        bodySearch.Tick(Run.Bodies, dt, allowed: !leg.Braking);
        if (!leg.Braking && progress.Stalled(leg.Along, dt)) return Stalled();
        if (Context.Recalled) leg.EndHere("dock button");
        StepState step = leg.Tick(dt, Context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);
        return Context.Recalled ? StateOutcome.Raise(FlightSignal.NoRock) : Arrived(leg);
    }

    /// <summary>Something the checks did not see holds the ship: the same way out as in drilling.</summary>
    protected virtual StateOutcome Stalled()
    {
        Run.BlockedDepth = Run.Depth;
        Run.BlockedInOre = false;
        FlightLog.Warn($"{Context.Tag} {StallName} stalled at depth={Run.Depth:0.000}: no progress for " +
                       $"{FlightLimits.NoProgressSeconds:0} s");
        return StateOutcome.Raise(FlightSignal.Blocked);
    }
}
