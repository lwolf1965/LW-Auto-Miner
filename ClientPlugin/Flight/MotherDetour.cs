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
    public static DetourFlight Plan(FlightContext context, Vector3D to, string what) =>
        Around(context, ShipAccess.BoxCentre(context.Grid), to, what, out _) is { Length: > 0 } way
            ? new DetourFlight(context, way, to)
            : null;

    /// <summary>
    /// The waypoints of a way round the mother ship, in the world; none when the straight way from
    /// <paramref name="from"/> to <paramref name="to"/> is free or no way round is known.
    /// </summary>
    /// <param name="viaExit">True when the home point is inside her box and the way ends on the dock line.</param>
    public static Vector3D[] Around(FlightContext context, Vector3D from, Vector3D to, string what, out bool viaExit)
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
                Vector3D[] world = box.ToWorld(result.Waypoints);
                string listed = "";
                foreach (Vector3D w in result.Waypoints) listed += $" ({w.X:0.0}, {w.Y:0.0}, {w.Z:0.0})";
                FlightLog.Info($"{context.Tag} DETOUR {what}: the straight way crosses the mother ship box ({box.Size.X:0} x " +
                               $"{box.Size.Y:0} x {box.Size.Z:0} m); first via {world.Length} waypoint(s) in her axes{listed}, " +
                               $"room {result.Margin:0} m");
                return world;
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
