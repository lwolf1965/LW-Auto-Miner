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
    public static Vector3D[] Around(FlightContext context, Vector3D from, Vector3D to)
    {
        CubeGridComponent mother = context.Plan.Mother.Grid;
        if (!ShipAccess.TryBoxSize(mother, out Vector3 size) || size.Length() < 1) return System.Array.Empty<Vector3D>();
        Pose pose = FlightContext.GridPoseOf(mother);
        Vector3 centre = ShipAccess.BoxCentreInGrid(mother);
        Vector3 lo = centre - size * 0.5f, hi = centre + size * 0.5f;
        DetourResult result = DetourMath.Plan(ToD(pose.ToLocal(from)), ToD(pose.ToLocal(to)), ToD(lo), ToD(hi));
        if (result.Kind != DetourKind.Around) return System.Array.Empty<Vector3D>();
        Vector3D[] world = new Vector3D[result.Waypoints.Length];
        for (int i = 0; i < world.Length; i++)
        {
            Vector3D w = result.Waypoints[i];
            world[i] = pose.ToWorld(new Vector3((float)w.X, (float)w.Y, (float)w.Z));
        }
        return world;
    }

    private static Vector3D ToD(Vector3 v) => new(v.X, v.Y, v.Z);
}
