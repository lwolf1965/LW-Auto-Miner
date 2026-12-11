using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// To the point straight out from the dock, turning to the docked rotation on the way. Anything in the way, rock too,
/// stops the flight; the rays look from the faces that lead.
/// </summary>
internal sealed class FlyHomeState : IFlightState
{
    private readonly FlightContext context;
    private TurningLeg leg;
    private LevelTravel level; // drills down: up and level first; null once above the home point
    private DetourFlight detour; // around the mother ship first, when the straight way crosses her
    private RouteFlight route; // through the corners found by Find way home, before anything else

    private const double TrafficInterval = 0.5;
    private double trafficAge = TrafficInterval;
    private bool holding; // another miner's room is near: the ship stands until it is free

    public FlyHomeState(FlightContext context) => this.context = context;

    /// <summary>
    /// Stands, dampeners holding, while another miner that goes first holds the room ahead, and goes on when it is free.
    /// The legs stand still too: their clock does not run.
    /// </summary>
    private bool HoldsForTraffic(double dt)
    {
        trafficAge += dt;
        if (trafficAge >= TrafficInterval)
        {
            trafficAge = 0;
            bool was = holding;
            holding = !context.WayIsClear(context.Routes.Home(), holdNear: true);
            // Only when the wait ends: a reset on every look would log "the way is clear" twice a second.
            if (was && !holding)
            {
                // The legs start again as after a wait for a miner: 11 Dec, M2 stood 3 m short of a 25 m corner after the hold
                // and ran into the time limit.
                context.StopWaiting();
                Resumed();
            }
        }
        if (!holding) return false;
        context.Input.Check();
        context.Input.Write(Vector3.Zero);
        return true;
    }

    public string Status => route != null ? FlightText.Returning(route.Along, route.Length)
        : detour != null ? FlightText.Returning(detour.Along, detour.Length)
        : level == null ? FlightText.Returning(leg?.Along ?? 0, leg?.Length ?? 0)
        : level.Turning ? FlightText.Turning
        : FlightText.Returning(level.Along, level.Length);

    public StatusLight Light => StatusLights.Return;

    public void Resumed()
    {
        route?.Resumed();
        detour?.Resumed();
        level?.Resumed();
        leg?.Resumed();
    }

    public StateOutcome Enter()
    {
        if (context.WayRoute is { Length: > 0 } corners)
        {
            // The corners of Find way home, flown with the rotation held: a miner with its drills in the rock cannot
            // turn on the spot. The way home from the last corner is looked at after them.
            context.WayRoute = null;
            route = new RouteFlight(context, corners);
            StepState begun = route.Begin();
            if (begun.Failure != StopReason.None) return StateOutcome.From(begun);
            if (!begun.Arrived) return StateOutcome.Running;
            route = null;
        }
        return BeginHome();
    }

    private StateOutcome BeginHome()
    {
        if (!context.Plan.Level)
        {
            detour = MotherDetour.Plan(context, context.HomePoint(), "home");
            if (detour != null) return StateOutcome.Running;
        }
        if (!context.Plan.Level || !IsFarFromHome(context)) return ToHomePoint();
        level = new LevelTravel(context,
            () => WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), context.HomePoint()), turnFirst: false, "home");
        return level.Begin() is { Failure: not StopReason.None } failed ? failed : StateOutcome.Running;
    }

    /// <summary>Far enough, level, for a miner with its drills down to climb and fly level.</summary>
    public static bool IsFarFromHome(FlightContext context)
    {
        Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), context.HomePoint());
        return LevelRoute.Across(way, LevelTravel.Up(context)).Length() > MiningScenario.LevelSkipDistance;
    }

    /// <summary>Straight to the home point, turning to the docked rotation on the way.</summary>
    private StateOutcome ToHomePoint()
    {
        if (!ShipAccess.TryCentreOfMass(context.Grid, out Vector3 centre)) return StateOutcome.Fail(StopReason.Error);
        Quaternion docked = context.HomePlace().Orientation;
        // Where the centre of mass is when the docked rotation has the middle of the ship box at the home point.
        Vector3D goal = context.HomePoint() +
                        Vector3.Transform(centre - ShipAccess.BoxCentreInGrid(context.Grid), docked);
        Vector3 way = WorldMath.Offset(ShipAccess.GridTransform(context.Grid).ToWorld(centre), goal);
        float distance = way.Length();
        // Too short to fly: the turn on the spot that follows does the turning.
        if (distance < MiningScenario.HomeSkipDistance) return StateOutcome.Completed;
        leg = new TurningLeg(context.Tag, context.Input,
            context.OwnGridCheck(),
            centre, way / distance, docked, MiningScenario.Approach(distance));
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        if (HoldsForTraffic(dt)) return StateOutcome.Running;
        if (route != null)
        {
            StepState flown = route.Tick(dt);
            if (flown.Failure != StopReason.None) return StateOutcome.From(flown);
            if (!flown.Arrived) return StateOutcome.Running;
            route = null;
            return BeginHome();
        }
        if (detour != null)
        {
            StepState around = detour.Tick(dt);
            if (around.Failure != StopReason.None) return StateOutcome.From(around);
            if (!around.Arrived) return StateOutcome.Running;
            detour = null;
            return ToHomePoint();
        }
        if (level == null) return StateOutcome.From(leg.Tick(dt, context.MotherSpeed));
        StateOutcome outcome = level.Tick(dt);
        if (outcome.Signal != FlightSignal.Completed) return outcome;
        level = null;
        return ToHomePoint();
    }
}
