using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Nose first towards the ore marker, to a stop before the rock.</summary>
internal sealed class ApproachState : IFlightState
{
    private readonly FlightContext context;
    private StraightLeg leg;
    private double length;

    public ApproachState(FlightContext context) => this.context = context;

    public string Status => leg is { Slowing: true } ? FlightText.Braking : FlightText.Travelling(leg?.Along ?? 0, length);

    public StatusLight Light => StatusLights.Approach;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter()
    {
        var path = context.Target.Position - ShipAccess.BoxCentre(context.Grid);
        length = path.Length();
        context.Line = Vector3.Normalize((Vector3)path);
        // From here the mother ship counts as an obstacle: only the miner's own grid is ignored.
        leg = new StraightLeg(context.Tag, context.Input,
            new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }), context.Plan.Nose,
            context.Line, MiningScenario.Approach(length), MiningScenario.RockStandOff);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        if (context.Recalled) leg.EndHere("dock button");
        var step = leg.Tick(dt, context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.Recall);
        context.RockAhead = leg.RockAhead;
        if (context.RockAhead != null) return StateOutcome.Completed;
        FlightLog.Info($"{context.Tag} DRILL not started: the rays saw no rock on the way to the marker");
        context.DoneReason = DoneReason.NoRockAtMarker;
        return StateOutcome.Raise(FlightSignal.NoRock);
    }
}
