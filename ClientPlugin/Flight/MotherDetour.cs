using System.Collections.Generic;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Finds out whether the straight way crosses the mother ship, and the way around it.</summary>
internal static class MotherDetour
{
    /// <summary>Room round the mother ship's box the exit point on the dock line has, more than the widest detour margin.</summary>
    private const double ExitRoom = 20;

    /// <summary>The mother ship's box in her own axes.</summary>
    private readonly record struct MotherBox(Pose Frame, Vector3 Size, Vector3 Low, Vector3 High)
    {
        public static bool TryRead(FlightContext context, out MotherBox box)
        {
            CubeGridComponent mother = context.Plan.Mother.Grid;
            if (!ShipAccess.TryBoxSize(mother, out Vector3 size) || size.Length() < 1)
            {
                box = default;
                return false;
            }
            Vector3 centre = ShipAccess.BoxCentreInGrid(mother);
            box = new MotherBox(FlightContext.GridPoseOf(mother), size, centre - size * 0.5f, centre + size * 0.5f);
            return true;
        }

        /// <summary>The way round the box from one world place to another, in her axes.</summary>
        public DetourResult Plan(Vector3D from, Vector3D to) =>
            DetourMath.Plan(ToD(Frame.ToLocal(from)), ToD(Frame.ToLocal(to)), ToD(Low), ToD(High));

        public Vector3D[] ToWorld(Vector3D[] local)
        {
            Vector3D[] world = new Vector3D[local.Length];
            for (int i = 0; i < world.Length; i++)
                world[i] = Frame.ToWorld(new Vector3((float)local[i].X, (float)local[i].Y, (float)local[i].Z));
            return world;
        }
    }

    /// <summary>
    /// A flight around the mother ship, or null when the straight way is free or no way around is known (the rays
    /// then stop the flight at the hull, as before).
    /// </summary>
    /// <param name="avoid">Waypoints that were tried and blocked: a way over one of them (10 m) is not chosen.</param>
    public static DetourFlight Plan(FlightContext context, Vector3D to, string what, IReadOnlyList<Vector3D> avoid = null) =>
        Around(context, ShipAccess.BoxCentre(context.Grid), to, what, out _, avoid, checkRock: true) is { Length: > 0 } way
            ? new DetourFlight(context, way, to)
            : null;

    /// <summary>A waypoint within this of a blocked one is the same waypoint.</summary>
    private const double AvoidRadius = 10;

    /// <summary>
    /// The first of the ways (shortest first) that is free of rock up to its last waypoint; the move from there to the
    /// goal is the state's own, and ends at the rock or the dock by design. When all are blocked, the first one that
    /// is not to be avoided: the rays stop it, and the flight tries the next way then.
    /// </summary>
    private static Vector3D[] Choose(FlightContext context, MotherBox box, DetourResult result, Vector3D from,
        IReadOnlyList<Vector3D> avoid, bool checkRock, string what)
    {
        IReadOnlyList<Vector3D[]> ways = result.Ways ?? new[] { result.Waypoints };
        VoxelBodies bodies = null;
        Vector3D[] fallback = null;
        for (int i = 0; i < ways.Count; i++)
        {
            Vector3D[] world = box.ToWorld(ways[i]);
            if (Avoided(world, avoid)) continue;
            if (!checkRock) return Report(world, ways[i], i);
            bodies ??= BodiesAround(context);
            if (FreeOfRock(context, bodies, from, world, out string refused)) return Report(world, ways[i], i);
            fallback ??= world;
            FlightLog.Info($"{context.Tag} DETOUR {what}: way {i + 1} of {ways.Count} is blocked by rock ({refused})");
        }
        if (fallback != null)
            FlightLog.Info($"{context.Tag} DETOUR {what}: every way is blocked by rock in the data; the shortest is tried");
        return fallback ?? System.Array.Empty<Vector3D>();

        Vector3D[] Report(Vector3D[] world, Vector3D[] local, int index = 0)
        {
            string listed = "";
            foreach (Vector3D w in local) listed += $" ({w.X:0.0}, {w.Y:0.0}, {w.Z:0.0})";
            FlightLog.Info($"{context.Tag} DETOUR {what}: the straight way crosses the mother ship box ({box.Size.X:0} x " +
                           $"{box.Size.Y:0} x {box.Size.Z:0} m); way {index + 1} of {ways.Count} via {world.Length} waypoint(s) " +
                           $"in her axes{listed}, room {result.Margin:0} m");
            return world;
        }
    }

    private static bool Avoided(Vector3D[] way, IReadOnlyList<Vector3D> avoid)
    {
        if (avoid == null) return false;
        foreach (Vector3D point in way)
            foreach (Vector3D blocked in avoid)
                if ((point - blocked).Length() < AvoidRadius) return true;
        return false;
    }

    private static VoxelBodies BodiesAround(FlightContext context)
    {
        if (context.Drill != null) return context.Drill.Bodies;
        VoxelBodies bodies = new(context.Session, context.Grid);
        bodies.Scan(VoxelBodies.Rays);
        return bodies;
    }

    /// <summary>The moves from the ship over the waypoints, each looked for in the asteroid data (rays first for the far bodies).</summary>
    private static bool FreeOfRock(FlightContext context, VoxelBodies bodies, Vector3D from, Vector3D[] way, out string refused)
    {
        refused = "";
        ShipAccess.TryBoxSize(context.Grid, out Vector3 minerSize);
        double grow = minerSize.Length() * 0.5 + 2;
        Vector3D a = from;
        foreach (Vector3D b in way)
        {
            Vector3 move = WorldMath.Offset(a, b);
            if (move.Length() >= MiningScenario.HomeSkipDistance)
            {
                bodies.CastAlong(a, Vector3.Normalize(move), move.Length(), grow);
                RockPathReport rock = RockPath.Check(context, bodies.Found, move, a);
                if (!rock.Clear)
                {
                    refused = $"move of {move.Length():0.0} m: {rock.Describe()}";
                    return false;
                }
            }
            a = b;
        }
        return true;
    }

    /// <summary>
    /// The waypoints of a way round the mother ship, in the world; none when the straight way from
    /// <paramref name="from"/> to <paramref name="to"/> is free or no way round is known.
    /// </summary>
    /// <param name="viaExit">True when the home point is inside her box and the way ends on the dock line.</param>
    public static Vector3D[] Around(FlightContext context, Vector3D from, Vector3D to, string what, out bool viaExit,
        IReadOnlyList<Vector3D> avoid = null, bool checkRock = false)
    {
        viaExit = false;
        if (!MotherBox.TryRead(context, out MotherBox box)) return System.Array.Empty<Vector3D>();
        DetourResult result = box.Plan(from, to);
        switch (result.Kind)
        {
            case DetourKind.Clear:
                return System.Array.Empty<Vector3D>();
            case DetourKind.NoWay:
                return NoWay(context, box, from, to, what, out viaExit);
            default:
                return Choose(context, box, result, from, avoid, checkRock, what);
        }
    }

    /// <summary>
    /// An end inside her box (a connector in a recess, the miner on the hull). The home point is reached out of the dock
    /// line: the way goes to a point on the line outside the box first (Lone 10 Dec).
    /// </summary>
    private static Vector3D[] NoWay(FlightContext context, MotherBox box, Vector3D from, Vector3D to, string what,
        out bool viaExit)
    {
        viaExit = false;
        if ((to - context.HomePoint()).Length() < 0.5 && ExitWay(context, box, from) is { } exit)
        {
            viaExit = true;
            FlightLog.Info($"{context.Tag} DETOUR {what}: the dock point is inside her box, way in over the dock line: " +
                           $"{exit.Length} waypoint(s), the last one on the dock line");
            return exit;
        }
        Vector3 localFrom = box.Frame.ToLocal(from), localTo = box.Frame.ToLocal(to);
        FlightLog.Warn($"{context.Tag} DETOUR none: {what}, NoWay, mother box {box.Size.X:0} x {box.Size.Y:0} x {box.Size.Z:0} m " +
                       $"from ({box.Low.X:0}, {box.Low.Y:0}, {box.Low.Z:0}) to ({box.High.X:0}, {box.High.Y:0}, {box.High.Z:0}) " +
                       $"in her axes, from ({localFrom.X:0}, {localFrom.Y:0}, {localFrom.Z:0}) to " +
                       $"({localTo.X:0}, {localTo.Y:0}, {localTo.Z:0})");
        return System.Array.Empty<Vector3D>();
    }

    /// <summary>
    /// The way to a dock point inside the mother ship's box: the waypoints round the box to a point on the dock line
    /// outside the box, and that point. Null when the miner itself is inside the box or no way round is known.
    /// </summary>
    private static Vector3D[] ExitWay(FlightContext context, MotherBox box, Vector3D from)
    {
        Vector3D min = ToD(box.Low), max = ToD(box.High);
        for (double distance = MiningScenario.Departure.Length; distance <= 400; distance += 5)
        {
            Vector3D exit = context.Home.BoxCentreOut(box.Frame, distance);
            if (DetourMath.Contains(ToD(box.Frame.ToLocal(exit)), min, max, ExitRoom)) continue;
            DetourResult result = box.Plan(from, exit);
            if (result.Kind == DetourKind.NoWay) return null;
            Vector3D[] around = result.Kind == DetourKind.Around ? box.ToWorld(result.Waypoints) : System.Array.Empty<Vector3D>();
            Vector3D[] way = new Vector3D[around.Length + 1];
            around.CopyTo(way, 0);
            way[^1] = exit;
            return way;
        }
        return null;
    }

    private static Vector3D ToD(Vector3 v) => new(v.X, v.Y, v.Z);
}
