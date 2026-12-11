using System;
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
    private Vector3D shipStart; // where the ship is: the rays look from here only
    private Queue<Vector3D> targets; // the places still to reach: the detour waypoints round the mother ship, then home
    private List<Vector3D> planned; // the corners found so far, the saved ones of the way out first
    private Vector3D[] savedCorners; // the corners of the way out the plan starts with, newest first
    private bool viaExit; // home is inside the mother ship's box: the last move is along the dock line, out of the box
    private Vector3D[] foundCorners = Array.Empty<Vector3D>(); // the corners of the first move, kept once the whole plan is done
    private bool firstSegment; // the move from here (or the last saved corner) is the one that is round the rock
    private VoxelBodies bodies; // the asteroid bodies: those of the drill run, or found by rays
    private int refusedRock, refusedBox, refusedRays; // moves the search turned down, by the check that did it
    private string firstRefused = "none"; // the first move turned down, for the log

    // The way round the mother ship is chosen by the rock in its moves; when no way home is found over it, the next way round is
    // tried, without the waypoints of the one that failed (M1, 11 Dec: the shortest way round led into an asteroid).
    private const int MaxDetourTries = 2;
    private readonly List<Vector3D> blockedWays = new();
    private Vector3D[] detourPoints = Array.Empty<Vector3D>();
    private Vector3D[] lastSaved = Array.Empty<Vector3D>();
    private string lastWhy = "";
    private int detourTries;

    // The mother ship moved while the miner was out: a way round her planned from scratch is a guess, and the way out is
    // known to be free (M1, 11 Dec: she moved 163 m, the planned way led into an asteroid, the way out had six corners).
    private const double MotherMovedMetres = 5, MotherTurnedDegrees = 5;
    private bool usesWayOut, wayOutFailed;
    private bool partialFlown; // the corners found before the failing move were flown once: no second time

    /// <summary>The directions a blocked move backs off in, besides the line out of the rock and away from the goal.</summary>
    private static readonly Vector3[] BackOffAxes =
        { new(0, 0, 1), new(0, 1, 0), new(0, -1, 0), new(1, 0, 0), new(-1, 0, 0), new(0, 0, -1) };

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
        if (!context.WayIsClear(context.Routes.Home(), holdNear: true)) return StateOutcome.Running;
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
    /// Plans the way from the last saved corner (or from the ship) to home through free space: asteroid data and the
    /// mother ship's box are looked at for every move. Round the mother ship it goes over the waypoints of the detour,
    /// and where a move is blocked it backs off, up to 300 m, and looks for a way round. The saved corners were flown
    /// before, but the mother ship may have moved since (Lone 9 Dec: her bottom faced the miners, the pads on top).
    /// </summary>
    private bool StartPlan(Vector3D[] saved, string why)
    {
        (lastSaved, lastWhy) = (saved, why);
        // A flight restored away from its place has no drill run: the asteroid bodies are found here, with rays.
        if (context.Drill != null) bodies = context.Drill.Bodies;
        else
        {
            bodies = new VoxelBodies(context.Session, context.Grid);
            bodies.Scan(VoxelBodies.Rays);
        }
        shipStart = ShipAccess.BoxCentre(context.Grid);
        (refusedRock, refusedBox, refusedRays, firstRefused) = (0, 0, 0, "none");
        searchTo = context.HomePoint();
        CubeGridComponent mother = context.Plan.Mother.Grid;
        motherCentre = ShipAccess.BoxCentre(mother);
        motherTurn = ShipAccess.GridTransform(mother).Orientation;
        ShipAccess.TryBoxSize(mother, out Vector3 motherSize);
        ShipAccess.TryBoxSize(context.Grid, out Vector3 minerSize);
        motherHalf = motherSize * 0.5f;
        float grow = minerSize.Length() * 0.5f + 2; // a ball round the miner box, and some room
        motherGrow = new Vector3(grow, grow, grow);
        // The saved corners are waypoints, not a checked way: thinning them dropped the straight ones without a look at
        // the rock between the rest (Lone 9 Dec: M5 stopped on corner 2 of 14). Every move between them is checked and,
        // where blocked, planned round.
        planned = new List<Vector3D>();
        (savedCorners, firstSegment) = (saved, true);
        foundCorners = Array.Empty<Vector3D>();
        Vector3D last = saved.Length > 0 ? saved[^1] : shipStart;
        targets = new Queue<Vector3D>(saved);
        int kept = targets.Count;
        detourPoints = MotherDetour.Around(context, last, searchTo, "home", out viaExit, blockedWays, checkRock: true);
        foreach (Vector3D waypoint in detourPoints)
            targets.Enqueue(waypoint);
        int waypoints = targets.Count - kept;
        targets.Enqueue(searchTo);
        FlightLog.Info($"{context.Tag} WAYHOME {why}: looking for a way through free space from here over " +
                       $"{kept} saved corner(s), {waypoints} waypoint(s) round the mother ship, " +
                       $"back off up to {MiningScenario.FreeWayDistances[^1]:0} m");
        BeginSegment(shipStart, targets.Dequeue());
        return true;
    }

    /// <summary>
    /// Looks for the way from one place to the next. Directions to back off in: along the line out of the rock, away
    /// from where it is going, and the six ship axes.
    /// </summary>
    private void BeginSegment(Vector3D from, Vector3D to)
    {
        Vector3 toGo = WorldMath.Offset(from, to);
        Quaternion turn = ShipAccess.GridTransform(context.Grid).Orientation;
        List<Vector3> retreats = new();
        if (context.Line.LengthSquared() > 0.5f) retreats.Add(-Vector3.Normalize(context.Line));
        if (toGo.LengthSquared() > 0.5f) retreats.Add(-Vector3.Normalize(toGo));
        foreach (Vector3 axis in BackOffAxes) retreats.Add(Vector3.Transform(axis, turn));
        search = FreeWay.Search(from, to, retreats, MiningScenario.FreeWayDistances, FreeLeg(shipStart),
            MiningScenario.FreeWayChecks).GetEnumerator();
    }

    /// <summary>One straight move of the ship box: the asteroid data, and from where the ship is also the rays.</summary>
    private System.Func<Vector3D, Vector3D, bool> FreeLeg(Vector3D start) => (a, b) =>
    {
        Vector3 way = WorldMath.Offset(a, b);
        if (way.Length() < MiningScenario.HomeSkipDistance) return true;
        // The body rays reach 80 m: the bodies along this move are found first, or a long move looks clear because the
        // data has no rock for it (M5, 11 Dec: a planned 300 m leg met terrain after 89 m).
        bodies.CastAlong(a, Vector3.Normalize(way), way.Length(), motherGrow.X);
        RockPathReport rock = RockPath.Check(context, bodies.Found, way, a);
        // No asteroid data is no rock: the bodies along this move were looked for just above, and a miner far from any
        // asteroid has none (M2, 11 Dec: above the mother ship, every move turned down as "no asteroid data").
        if (rock.Known && !rock.Clear) return Refused(ref refusedRock, "rock", a, b, rock.Describe());
        // The mother ship is no rock: her box, widened by the miner's, is in the way except at the dock itself.
        bool atHome = (b - searchTo).Length() < 0.5;
        Vector3 half = atHome ? motherHalf : motherHalf + motherGrow;
        // A start already inside the widened box (a miner a few metres off her hull, M1 11 Dec) would fail every move: then
        // only her own box is in the way, and a start inside that (a recess) leaves the box out of the check.
        if (!atHome && SegmentBox.Hits(a, a, motherCentre, motherTurn, half)) half = motherHalf;
        bool startInBox = SegmentBox.Hits(a, a, motherCentre, motherTurn, motherHalf);
        if (!(atHome && viaExit) && !startInBox && // the last move along the dock line is out of the box by design
            SegmentBox.Hits(a, b, motherCentre, motherTurn, half))
            return Refused(ref refusedBox, $"mother box (half {half.X:0} x {half.Y:0} x {half.Z:0}, atHome={atHome}, startInBox={startInBox})", a, b, "");
        return (a - start).Length() > 0.5 || IsClear(b) || Refused(ref refusedRays, "rays (a grid in the way)", a, b, "");
    };

    /// <summary>Counts a turned down move, and logs the first one; always false.</summary>
    private bool Refused(ref int count, string check, Vector3D a, Vector3D b, string detail)
    {
        count++;
        if (firstRefused == "none")
            firstRefused = $"{check} {detail}, move {WorldMath.Offset(a, b).Length():0.0} m from {(a - shipStart).Length():0.0} m from the ship";
        return false;
    }

    private StateOutcome TickSearch()
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalMilliseconds < MiningScenario.FreeWayTickMilliseconds)
        {
            if (!search.MoveNext())
            {
                search = null;
                if (usesWayOut && !wayOutFailed)
                {
                    (wayOutFailed, usesWayOut) = (true, false);
                    FlightLog.Info($"{context.Tag} WAYHOME no way home over the way out ({refusedRock} moves turned down by rock): planned anew");
                    return StartPlan(Array.Empty<Vector3D>(), "way out failed") ? StateOutcome.Running : StateOutcome.Fail(StopReason.Blocked);
                }
                if (detourPoints.Length > 0 && !viaExit && detourTries < MaxDetourTries)
                {
                    detourTries++;
                    blockedWays.AddRange(detourPoints);
                    FlightLog.Info($"{context.Tag} WAYHOME no way home over the waypoints round the mother ship ({refusedRock} moves " +
                                   $"turned down by rock): the next way round (try {detourTries} of {MaxDetourTries})");
                    return StartPlan(lastSaved, lastWhy) ? StateOutcome.Running : StateOutcome.Fail(StopReason.Blocked);
                }
                // The corners found so far are free: the miner flies them and gets nearer, and the flight to home plans its own way
                // round the mother ship from there (Lone, 11 Dec: M5, 387 m out, was stopped by the one move near her).
                if (!partialFlown && planned.Count > 0)
                {
                    partialFlown = true;
                    KeepWay(foundCorners);
                    context.WayRoute = planned.ToArray();
                    FlightLog.Info($"{context.Tag} WAYHOME no way through free space all the way (rock {refusedRock}, mother box {refusedBox}; " +
                                   $"the first: {firstRefused}): flies the {planned.Count} corner(s) found, then looks again");
                    return StateOutcome.Completed;
                }
                FlightLog.Warn($"{context.Tag} WAYHOME no way through free space within " +
                               $"{MiningScenario.FreeWayDistances[^1]:0} m: stopped, pilot interaction required; moves turned down: " +
                               $"rock {refusedRock}, mother box {refusedBox}, rays {refusedRays}; the first: {firstRefused}");
                return StateOutcome.Fail(StopReason.Blocked);
            }
            if (search.Current is not { } way) continue;
            bool last = targets.Count == 0;
            if (firstSegment) foundCorners = way[..^1];
            firstSegment = false;
            planned.AddRange(last ? way[..^1] : way); // home itself is flown after the corners
            if (!last)
            {
                BeginSegment(way[^1], targets.Dequeue());
                continue;
            }
            search = null;
            KeepWay(foundCorners); // only a plan that is found replaces the way out: a failed one left corners behind (11 Dec)
            context.WayRoute = planned.Count > 0 ? planned.ToArray() : null;
            FlightLog.Info($"{context.Tag} WAYHOME way home planned: {planned.Count} corner(s)");
            return StateOutcome.Completed;
        }
        return StateOutcome.Running;
    }

    /// <summary>
    /// The corners the miner is known to fly become its way out: the saved ones it flies back through, and the ones found
    /// round the rock, then where it is now. A stop on the way and a Dock press go on from them, not from the old way.
    /// The corners near the mother ship are not kept: she may move, and they are planned again.
    /// </summary>
    private void KeepWay(Vector3D[] found)
    {
        // With saved corners the new ones lie at the mother ship's end of the way, with none they lie at the rock.
        List<Vector3D> way = new(savedCorners);
        if (savedCorners.Length == 0) way.AddRange(found);
        else found = Array.Empty<Vector3D>();
        if (way.Count == 0) return;
        way.Reverse(); // the way out starts at the dock
        // Where the miner is now is a corner of the way only if it is not the last one already: a try that ended where the
        // last one did added a corner each time (M2, 11 Dec: 4, 5, 6 ... 11 corners from tries that moved 2 m).
        if ((way[^1] - shipStart).Length() >= MiningScenario.HomeSkipDistance) way.Add(shipStart);
        context.ReplaceWay(way);
        FlightLog.Info($"{context.Tag} WAYHOME way out kept for the next stop: {savedCorners.Length} saved and {found.Length} new corner(s)");
    }

    private bool IsClear(Vector3D to)
    {
        Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), to);
        if (way.Length() < MiningScenario.HomeSkipDistance) return true;
        // Looked at from the faces the flight leads with (a slanted way leads with more than one): the rays of the look
        // here and of the flight must be the same ones, or a way found clear here stops the flight later.
        return context.LookAlong(way).InTheWay == null;
    }

    /// <summary>
    /// The way back over the corners of the way out, from the first one the miner can fly to, when the mother ship has
    /// moved or turned since the trip began and the straight way home is clear. Null when she has not, or no corner is free.
    /// </summary>
    private Vector3D[] WayOutAfterMotherMoved()
    {
        (double metres, double degrees) = context.HomeMoved();
        if (metres < MotherMovedMetres && degrees < MotherTurnedDegrees) return null;
        Vector3D[] back = context.WayBack();
        int first = WayBack.FirstClear(back, IsClear);
        if (first < 0) return null;
        usesWayOut = true;
        Vector3D[] route = WayBack.Route(back, first);
        FlightLog.Info($"{context.Tag} WAYHOME the mother ship moved ({metres:0.0} m, {degrees:0.0} deg): back over " +
                       $"{route.Length} corner(s) of the way out, from the {first + 1}. newest");
        return route;
    }

    /// <summary>
    /// The saved corners go on only while each is not farther from home than the one before (the miner first): at the first
    /// one that is, the list is forgotten and the way is planned anew from the last one kept. The place of the miner is the
    /// start of the way out for the next trip (Lone, 11 Dec).
    /// </summary>
    private Vector3D[] NotFurtherFromHome(Vector3D[] route)
    {
        if (route.Length == 0) return route;
        Vector3D home = context.HomePoint(), here = ShipAccess.BoxCentre(context.Grid);
        Vector3D[] kept = WayBack.NotFurther(route, (here - home).Length(), corner => (corner - home).Length());
        if (kept.Length < route.Length)
            FlightLog.Info($"{context.Tag} WAYHOME the next saved corner is farther from home than the one before: " +
                           $"{route.Length - kept.Length} of {route.Length} corner(s) forgotten, the way is planned anew from the {kept.Length}. one");
        return kept;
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
        Sighting seen = context.LookAlong(direction * length);
        Vector3D[] saved = Array.Empty<Vector3D>();
        if (seen.InTheWay is { } blockedBy)
        {
            if (TryWayBack(blockedBy))
            {
                saved = context.WayRoute;
                context.WayRoute = null;
            }
            else if (StartPlan(saved, $"blocked by '{blockedBy.Name}' at {blockedBy.Distance:0.0} m and no saved corner is free"))
                return StateOutcome.Running;
            else
            {
                // No waiting and no retry: a pilot has to free the miner (Lone 9 Dec).
                FlightLog.Info($"{context.Tag} WAYHOME blocked: '{blockedBy.Name}' at {blockedBy.Distance:0.0} of {length:0.0} m, " +
                               $"no way back through saved waypoints: stopped, pilot interaction required, parts: {blockedBy.Parts}");
                return StateOutcome.Fail(StopReason.Blocked);
            }
        }
        if (saved.Length == 0 && !context.Plan.Level && !wayOutFailed && WayOutAfterMotherMoved() is { } wayOut)
            saved = wayOut;
        saved = NotFurtherFromHome(saved);
        // The way from the last saved corner (or from here) to home is looked at too: the mother ship may have moved.
        if (!context.Plan.Level && StartPlan(saved, saved.Length > 0 ? "way back found" : "way clear")) return StateOutcome.Running;
        if (saved.Length > 0)
        {
            context.WayRoute = saved;
            return StateOutcome.Completed;
        }
        FlightLog.Info($"{context.Tag} WAYHOME clear: {length:0.0} m, {context.DescribeHomeMove()}");
        return StateOutcome.Completed;
    }
}
