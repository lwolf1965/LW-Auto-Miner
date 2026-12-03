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

    public ApproachState(FlightContext context) => this.context = context;

    public string Status => detour != null ? FlightText.Travelling(detour.Along, detour.Length)
        : leg is { Slowing: true } ? FlightText.Braking : FlightText.Travelling(leg?.Along ?? 0, length);

    public StatusLight Light => StatusLights.Approach;

    public void Resumed()
    {
        detour?.Resumed();
        leg?.Resumed();
    }

    public StateOutcome Enter()
    {
        // The first trip, straight over open space: if the way crosses the mother ship, go around her first.
        if (context.SavePoint == null && !context.Plan.Level)
            detour = MotherDetour.Plan(context, context.Target.Position, "out");
        return detour != null ? StateOutcome.Running : BeginLeg();
    }

    private StateOutcome BeginLeg()
    {
        Vector3 path = context.SavePoint == null
            ? WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), context.Target.Position)
            : context.WayToSavePoint();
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
            new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }), context.Plan.Nose,
            context.Line, MiningScenario.Approach(length),
            context.SavePoint == null ? MiningScenario.RockStandOff : null);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        if (detour != null)
        {
            if (context.Recalled) detour.EndHere("dock button");
            StepState around = detour.Tick(dt);
            if (around.Failure != StopReason.None) return StateOutcome.From(around);
            if (!around.Arrived) return StateOutcome.Running;
            detour = null;
            if (context.Recalled) return StateOutcome.Raise(FlightSignal.Recall);
            return BeginLeg();
        }
        if (context.Recalled) leg.EndHere("dock button");
        StepState step = leg.Tick(dt, context.MotherSpeed);
        if (!step.Arrived) return StateOutcome.From(step);
        if (context.Recalled) return StateOutcome.Raise(FlightSignal.Recall);
        if (context.SavePoint != null) return StateOutcome.Raise(FlightSignal.AtSavePoint);
        context.RockAhead = leg.RockAhead;
        if (context.RockAhead != null) return StateOutcome.Completed;
        FlightLog.Info($"{context.Tag} DRILL not started: the rays saw no rock on the way to the marker");
        context.DoneReason = DoneReason.NoRockAtMarker;
        return StateOutcome.Raise(FlightSignal.NoRock);
    }
}
