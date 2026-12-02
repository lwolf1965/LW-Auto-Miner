using ClientPlugin.Probe;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Waits where it is until there is an antenna link to the mother ship, she has stopped and no other miner is in the
/// way home, then looks along the straight way home. Something in the way stops the flight.
/// </summary>
internal sealed class FindWayHomeState : IFlightState
{
    private readonly FlightContext context;
    private const double TrafficInterval = 0.5;

    private readonly WayHomeWatch watch = new();
    private double trafficAge = TrafficInterval;
    private WayHomeWait? shown;

    public FindWayHomeState(FlightContext context) => this.context = context;

    public string Status => shown switch
    {
        WayHomeWait.NoSignal => FlightText.FindWayHomeNoSignal,
        WayHomeWait.MotherMoving => FlightText.FindWayHomeMotherMoving,
        _ => FlightText.FindWayHome
    };

    public StatusLight Light => StatusLights.Waiting;

    public StateOutcome Enter()
    {
        context.Input.Write(Vector3.Zero);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        context.Input.Check();
        context.Input.Write(Vector3.Zero); // the dampeners hold the ship while it waits
        bool linked = context.MotherSeen && HomeLink.Linked(context.Session, context.Grid, context.Plan.Mother.Grid);
        WayHomeWait wait = watch.Update(linked, context.RealMotherSpeed, dt);
        if (wait != shown)
        {
            shown = wait;
            FlightLog.Info($"{context.Tag} WAYHOME {wait}: mother seen={context.MotherSeen}, link={linked}, " +
                           $"mother speed={(context.MotherSeen ? context.RealMotherSpeed.ToString("0.000") : "unknown")}" +
                           (context.MotherSeen ? $", {context.DescribeHomeMove()}" : ""));
        }
        if (wait != WayHomeWait.Ready)
        {
            context.StopWaiting();
            return StateOutcome.Running;
        }
        // The other miners first: the rays would take a flying one for an obstacle.
        trafficAge += dt;
        if (trafficAge < TrafficInterval) return StateOutcome.Running;
        trafficAge = 0;
        if (!context.WayIsClear(context.Routes.Home())) return StateOutcome.Running;
        context.StopWaiting();
        return CheckWay();
    }

    private StateOutcome CheckWay()
    {
        Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), context.HomePoint());
        float length = way.Length();
        if (length < MiningScenario.HomeSkipDistance) return StateOutcome.Completed;
        Vector3 direction = way / length;
        // Drills down: the way starts straight up. The level part and the way down are watched in flight.
        if (context.Plan.Level && FlyHomeState.IsFarFromHome(context))
        {
            double climb = LevelTravel.ClimbLeft(context);
            if (climb < MiningScenario.LevelShortest) return StateOutcome.Completed;
            (length, direction) = ((float)climb, LevelTravel.Up(context));
        }
        Vector3 local = Vector3.Transform(direction, Quaternion.Inverse(ShipAccess.GridTransform(context.Grid).Orientation));
        Vector3 face = ShipAxes.NearestAxis(local).Axis;
        Sighting seen = new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }).Find(face, direction, length);
        if (seen.InTheWay is { } hit)
        {
            FlightLog.Info($"{context.Tag} WAYHOME blocked: '{hit.Name}' at {hit.Distance:0.0} of {length:0.0} m, parts: {hit.Parts}");
            return StateOutcome.Fail(StopReason.Obstacle, FlightText.Obstacle(hit.Name));
        }
        FlightLog.Info($"{context.Tag} WAYHOME clear: {length:0.0} m, {context.DescribeHomeMove()}");
        return StateOutcome.Completed;
    }
}
