using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Finds out whether the straight way crosses the mother ship, and the way around it.</summary>
internal static class MotherDetour
{
    /// <summary>
    /// A flight around the mother ship, or null when the straight way is free or no way around is known (the rays
    /// then stop the flight at the hull, as before).
    /// </summary>
    public static DetourFlight Plan(FlightContext context, Vector3D to, string what)
    {
        CubeGridComponent mother = context.Plan.Mother.Grid;
        if (!ShipAccess.TryBoxSize(mother, out Vector3 size) || size.Length() < 1) return null;
        Pose pose = FlightContext.GridPoseOf(mother);
        Vector3 centre = ShipAccess.BoxCentreInGrid(mother);
        Vector3 lo = centre - size * 0.5f, hi = centre + size * 0.5f;
        Vector3 from = pose.ToLocal(ShipAccess.BoxCentre(context.Grid));
        Vector3 aim = pose.ToLocal(to);
        DetourResult result = DetourMath.Plan(ToD(from), ToD(aim), ToD(lo), ToD(hi));
        switch (result.Kind)
        {
            case DetourKind.Clear:
                return null;
            case DetourKind.NoWay:
                if (what == "home" && ExitWay(context, pose, lo, hi, from) is { } viaExit)
                {
                    FlightLog.Info($"{context.Tag} DETOUR {what}: the dock point is inside her box, way out of the dock line: " +
                                   $"{viaExit.Length} waypoint(s), the last one on the dock line");
                    return new DetourFlight(context, viaExit, to);
                }
                FlightLog.Warn($"{context.Tag} DETOUR {what}: the straight way may cross the mother ship and no way around is " +
                               "known (an end is inside her box, or no waypoint is free)");
                return null;
        }
        Vector3D[] world = new Vector3D[result.Waypoints.Length];
        string listed = "";
        for (int i = 0; i < world.Length; i++)
        {
            Vector3D w = result.Waypoints[i];
            world[i] = pose.ToWorld(new Vector3((float)w.X, (float)w.Y, (float)w.Z));
            listed += $" ({w.X:0.0}, {w.Y:0.0}, {w.Z:0.0})";
        }
        FlightLog.Info($"{context.Tag} DETOUR {what}: the straight way crosses the mother ship box ({size.X:0} x {size.Y:0} x " +
                       $"{size.Z:0} m); first via {world.Length} waypoint(s) in her axes{listed}, room {result.Margin:0} m");
        return new DetourFlight(context, world, to);
    }

    /// <summary>
    /// The waypoints of a way round the mother ship, in the world; none when the straight way from
    /// <paramref name="from"/> to <paramref name="to"/> is free or no way round is known.
    /// </summary>
    public static Vector3D[] Around(FlightContext context, Vector3D from, Vector3D to, out bool viaExit)
    {
        viaExit = false;
        CubeGridComponent mother = context.Plan.Mother.Grid;
        if (!ShipAccess.TryBoxSize(mother, out Vector3 size) || size.Length() < 1) return System.Array.Empty<Vector3D>();
        Pose pose = FlightContext.GridPoseOf(mother);
        Vector3 centre = ShipAccess.BoxCentreInGrid(mother);
        Vector3 lo = centre - size * 0.5f, hi = centre + size * 0.5f;
        Vector3 localFrom = pose.ToLocal(from), localTo = pose.ToLocal(to);
        DetourResult result = DetourMath.Plan(ToD(localFrom), ToD(localTo), ToD(lo), ToD(hi));
        if (result.Kind == DetourKind.Clear) return System.Array.Empty<Vector3D>();
        if (result.Kind == DetourKind.NoWay)
        {
            // An end inside her box (a connector in a recess, the miner on the hull). The home point is reached out of the
            // dock line: the way goes to a point on the line outside the box first (Lone 10 Dec).
            Vector3D[] exit = (to - context.HomePoint()).Length() < 0.5 ? ExitWay(context, pose, lo, hi, localFrom) : null;
            if (exit != null)
            {
                viaExit = true;
                FlightLog.Info($"{context.Tag} DETOUR home: the dock point is inside her box, way in over the dock line: " +
                               $"{exit.Length} waypoint(s), the last one on the dock line");
                return exit;
            }
            FlightLog.Info($"{context.Tag} DETOUR none: {result.Kind}, mother box {size.X:0} x {size.Y:0} x {size.Z:0} m " +
                           $"from ({lo.X:0}, {lo.Y:0}, {lo.Z:0}) to ({hi.X:0}, {hi.Y:0}, {hi.Z:0}) in her axes, " +
                           $"from ({localFrom.X:0}, {localFrom.Y:0}, {localFrom.Z:0}) to ({localTo.X:0}, {localTo.Y:0}, {localTo.Z:0})");
            return System.Array.Empty<Vector3D>();
        }
        return ToWorld(pose, result.Waypoints);
    }

    /// <summary>Room round the mother ship's box the exit point on the dock line has, more than the widest detour margin.</summary>
    private const double ExitRoom = 20;

    /// <summary>
    /// The way to a dock point inside the mother ship's box: the waypoints round the box to a point on the dock line
    /// outside the box, and that point. Null when the miner itself is inside the box or no way round is known.
    /// </summary>
    private static Vector3D[] ExitWay(FlightContext context, Pose pose, Vector3 lo, Vector3 hi, Vector3 localFrom)
    {
        Vector3D min = ToD(lo), max = ToD(hi);
        Pose motherPose = FlightContext.GridPoseOf(context.Plan.Mother.Grid);
        for (double distance = MiningScenario.Departure.Length; distance <= 400; distance += 5)
        {
            Vector3D exit = context.Home.BoxCentreOut(motherPose, distance);
            Vector3 localExit = pose.ToLocal(exit);
            if (DetourMath.Contains(ToD(localExit), min, max, ExitRoom)) continue;
            DetourResult result = DetourMath.Plan(ToD(localFrom), ToD(localExit), min, max);
            if (result.Kind == DetourKind.NoWay) return null;
            Vector3D[] around = result.Kind == DetourKind.Around ? ToWorld(pose, result.Waypoints) : System.Array.Empty<Vector3D>();
            Vector3D[] way = new Vector3D[around.Length + 1];
            around.CopyTo(way, 0);
            way[^1] = exit;
            return way;
        }
        return null;
    }

    private static Vector3D[] ToWorld(Pose pose, Vector3D[] local)
    {
        Vector3D[] world = new Vector3D[local.Length];
        for (int i = 0; i < world.Length; i++)
        {
            Vector3D w = local[i];
            world[i] = pose.ToWorld(new Vector3((float)w.X, (float)w.Y, (float)w.Z));
        }
        return world;
    }

    private static Vector3D ToD(Vector3 v) => new(v.X, v.Y, v.Z);
}
