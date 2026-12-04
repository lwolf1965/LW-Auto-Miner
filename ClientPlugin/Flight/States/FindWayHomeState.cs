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
    private const double BlockedLogSeconds = 30;

    private readonly WayHomeWatch watch = new();
    private double trafficAge = TrafficInterval;
    private WayHomeWait? shown;
    private bool blocked;
    private double blockedSeconds, blockedLogAge;

    public FindWayHomeState(FlightContext context) => this.context = context;

    public string Status => blocked ? FlightText.FindWayHomeBlocked : shown switch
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
        if (blocked) { blockedSeconds += dt; blockedLogAge += dt; }
        if (trafficAge < TrafficInterval) return StateOutcome.Running;
        trafficAge = 0;
        if (!context.WayIsClear(context.Routes.Home())) return StateOutcome.Running;
        context.StopWaiting();
        return CheckWay();
    }

    /// <summary>The straight way is blocked: through the saved corners of the way out, from the first one that is free.</summary>
    private bool TryWayBack(Obstacle hit)
    {
        Vector3D[] back = context.WayBack();
        int first = WayBack.FirstClear(back, IsClear);
        if (first < 0) return false;
        context.WayRoute = WayBack.Route(back, first);
        FlightLog.Info($"{context.Tag} WAYHOME blocked by '{hit.Name}' at {hit.Distance:0.0} m: back through " +
                       $"{context.WayRoute.Length} saved waypoint(s), from the {first + 1}. newest");
        return true;
    }

    private bool IsClear(Vector3D to)
    {
        Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), to);
        float length = way.Length();
        if (length < MiningScenario.HomeSkipDistance) return true;
        Vector3 direction = way / length;
        Vector3 local = Vector3.Transform(direction, Quaternion.Inverse(ShipAccess.GridTransform(context.Grid).Orientation));
        Vector3 face = ShipAxes.NearestAxis(local).Axis;
        return new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }).Find(face, direction, length).InTheWay == null;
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
        if (seen.InTheWay is { } blockedBy && TryWayBack(blockedBy))
            return StateOutcome.Completed;
        if (seen.InTheWay is { } hit)
        {
            // The flight does not end and the home stays: the miner waits and looks again until the way is free, for
            // instance when a pilot has flown it clear of the rock (Lone 4 Dec, M1 lost its home this way).
            if (!blocked || blockedLogAge >= BlockedLogSeconds)
            {
                FlightLog.Info($"{context.Tag} WAYHOME blocked: '{hit.Name}' at {hit.Distance:0.0} of {length:0.0} m, " +
                               $"waiting for a free way ({blockedSeconds:0} s), parts: {hit.Parts}");
                blockedLogAge = 0;
            }
            blocked = true;
            return StateOutcome.Running;
        }
        if (blocked) FlightLog.Info($"{context.Tag} WAYHOME the way is free again after {blockedSeconds:0} s");
        blocked = false;
        FlightLog.Info($"{context.Tag} WAYHOME clear: {length:0.0} m, {context.DescribeHomeMove()}");
        return StateOutcome.Completed;
    }
}
