using System.Collections.Generic;
using System.Diagnostics;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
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
    private IEnumerator<Vector3D[]> search; // the way through free space, looked for a few checks at a time
    private Vector3D searchTo;
    private Vector3D motherCentre;
    private Quaternion motherTurn;
    private Vector3 motherHalf, motherGrow;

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
        if (search != null) return TickSearch();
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

    /// <summary>
    /// The straight way home is blocked and no corner of the way out is free: back off in free space, up to 300 m, and
    /// look for a way round. Directions: along the line out of the rock, away from the blocked way, and the six ship axes.
    /// </summary>
    private bool StartSearch(Obstacle hit, Vector3 toHome)
    {
        if (context.Drill == null) return false;
        Vector3D from = ShipAccess.BoxCentre(context.Grid);
        searchTo = context.HomePoint();
        CubeGridComponent mother = context.Plan.Mother.Grid;
        motherCentre = ShipAccess.BoxCentre(mother);
        motherTurn = ShipAccess.GridTransform(mother).Orientation;
        ShipAccess.TryBoxSize(mother, out Vector3 motherSize);
        ShipAccess.TryBoxSize(context.Grid, out Vector3 minerSize);
        motherHalf = motherSize * 0.5f;
        float grow = minerSize.Length() * 0.5f + 2; // a ball round the miner box, and some room
        motherGrow = new Vector3(grow, grow, grow);
        Quaternion turn = ShipAccess.GridTransform(context.Grid).Orientation;
        List<Vector3> retreats = new();
        if (context.Line.LengthSquared() > 0.5f) retreats.Add(-Vector3.Normalize(context.Line));
        retreats.Add(-toHome);
        foreach (Vector3 axis in new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, -1) })
            retreats.Add(Vector3.Transform(axis, turn));
        search = FreeWay.Search(from, searchTo, retreats, MiningScenario.FreeWayDistances, FreeLeg(from),
            MiningScenario.FreeWayChecks).GetEnumerator();
        FlightLog.Info($"{context.Tag} WAYHOME blocked by '{hit.Name}' at {hit.Distance:0.0} m and no saved corner is free: " +
                       $"looking for a way through free space, back off up to {MiningScenario.FreeWayDistances[^1]:0} m");
        return true;
    }

    /// <summary>One straight move of the ship box: the asteroid data, and from where the ship is also the rays.</summary>
    private System.Func<Vector3D, Vector3D, bool> FreeLeg(Vector3D start) => (a, b) =>
    {
        Vector3 way = WorldMath.Offset(a, b);
        if (way.Length() < MiningScenario.HomeSkipDistance) return true;
        if (!RockPath.Check(context, context.Drill.Bodies.Found, way, a).Clear) return false;
        // The mother ship is no rock: her box, widened by the miner's, is in the way except at the dock itself.
        if (SegmentBox.Hits(a, b, motherCentre, motherTurn, (b - searchTo).Length() < 0.5 ? motherHalf : motherHalf + motherGrow))
            return false;
        return (a - start).Length() > 0.5 || IsClear(b);
    };

    private StateOutcome TickSearch()
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalMilliseconds < MiningScenario.FreeWayTickMilliseconds)
        {
            if (!search.MoveNext())
            {
                search = null;
                FlightLog.Warn($"{context.Tag} WAYHOME no way through free space within " +
                               $"{MiningScenario.FreeWayDistances[^1]:0} m: stopped, pilot interaction required");
                return StateOutcome.Fail(StopReason.Blocked);
            }
            if (search.Current is not { } way) continue;
            search = null;
            context.WayRoute = way[..^1]; // the corners before home; the way home itself follows
            FlightLog.Info($"{context.Tag} WAYHOME way through free space: {way.Length - 1} corner(s), " +
                           $"{(way.Length > 1 ? (way[0] - ShipAccess.BoxCentre(context.Grid)).Length() : 0):0} m to the first");
            return StateOutcome.Completed;
        }
        return StateOutcome.Running;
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
        if (seen.InTheWay is { } blocked && StartSearch(blocked, direction)) return StateOutcome.Running;
        if (seen.InTheWay is { } hit)
        {
            // No waiting and no retry: a pilot has to free the miner (Lone 9 Dec).
            FlightLog.Info($"{context.Tag} WAYHOME blocked: '{hit.Name}' at {hit.Distance:0.0} of {length:0.0} m, " +
                           $"no way back through saved waypoints: stopped, pilot interaction required, parts: {hit.Parts}");
            return StateOutcome.Fail(StopReason.Blocked);
        }
        FlightLog.Info($"{context.Tag} WAYHOME clear: {length:0.0} m, {context.DescribeHomeMove()}");
        return StateOutcome.Completed;
    }
}
