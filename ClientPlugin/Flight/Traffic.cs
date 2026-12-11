using System;
using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>A box on the world axes.</summary>
internal readonly record struct WorldBox(Vector3D Centre, Vector3D Size);

/// <summary>
/// The room one flying miner needs: where it is and the line it still has to fly, through the points of
/// <c>Path</c>, and the deposit box it works in, if any. <c>Radius</c> holds the ship at any rotation.
/// </summary>
internal sealed record Claim(string Tag, string Name, double Radius, IReadOnlyList<Vector3D> Path, WorldBox? Work = null)
{
    /// <summary>Tells the miners apart; two can have one tag.</summary>
    public string Key { get; init; } = Tag;

    /// <summary>
    /// The way still to fly to the dock, in metres; null when the miner is not on its way home. A miner that is nearer the dock
    /// goes first (11 Dec: M5 waited 4 minutes while M2 left the dock for its next trip).
    /// </summary>
    public double? Remaining { get; init; }

    /// <summary>A miner that waits to leave its dock: a miner on its way home does not wait for it.</summary>
    public bool Yielding { get; init; }
}

/// <summary>A miner that is in the way of another one. Distances are between the lines, boxes and ship centres.</summary>
internal sealed record Blocker(string Tag, string Name, double Distance, double Needed)
{
    public string Key { get; init; } = Tag;
}

/// <summary>What one flight sees of the others.</summary>
internal interface ITraffic
{
    /// <summary>The room the other flying miners need now. A miner that waits in its dock needs none.</summary>
    IEnumerable<Claim> ClaimsExcept(string key);

    /// <summary>The ore markers the other flights work on, with the miner's name.</summary>
    IReadOnlyList<(string Name, OreTarget Target)> TargetsExcept(string key);
}

/// <summary>When the way of one miner is clear of the others. Pure.</summary>
internal static class TrafficRules
{
    /// <summary>Free room between two ships, in metres, on top of their radii.</summary>
    public const double Margin = 2;

    /// <summary>How finely a line is stepped along to find its distance to a box, in metres.</summary>
    private const double BoxStep = 0.5;

    /// <summary>
    /// How far around a miner at work its room reaches, in metres (4 Dec: M5 in a 199 m ice asteroid held the whole box
    /// and M1, 700 m away, had to wait for it).
    /// </summary>
    public const double WorkReach = 40;

    /// <summary>The part of a deposit box within <paramref name="reach"/> of a point; null when it is not near.</summary>
    public static WorldBox? Near(in WorldBox box, Vector3D point, double reach)
    {
        Vector3D low = Vector3D.Max(box.Centre - box.Size * 0.5, point - new Vector3D(reach)),
            high = Vector3D.Min(box.Centre + box.Size * 0.5, point + new Vector3D(reach));
        if (high.X < low.X || high.Y < low.Y || high.Z < low.Z) return null;
        return new WorldBox((low + high) * 0.5, high - low);
    }

    /// <summary>How near another miner's room a miner on its way home flies before it stops and waits, in metres.</summary>
    public const double HoldDistance = 50;

    /// <summary>
    /// Whether the other miner does not hold the wanted one: a miner on its way home goes before one that leaves its
    /// dock and before one that is farther from the dock.
    /// </summary>
    public static bool Yields(Claim wanted, Claim other) =>
        wanted.Remaining != null && (other.Yielding || other.Remaining > wanted.Remaining);

    /// <summary>Of the blockers, those within <see cref="HoldDistance"/> and their room of where the wanted one is now.</summary>
    public static List<Blocker> Close(Claim wanted, IReadOnlyList<Claim> others, IEnumerable<Blocker> blockers)
    {
        Claim here = wanted with { Path = new[] { wanted.Path[0] }, Work = null };
        return blockers.Where(b => others.FirstOrDefault(o => o.Key == b.Key) is { } other &&
                                   Distance(here, other) < b.Needed + HoldDistance).ToList();
    }

    /// <summary>The miners whose room the wanted one would cross, the nearest first.</summary>
    public static List<Blocker> Blockers(Claim wanted, IEnumerable<Claim> others) => others
        .Where(o => !Yields(wanted, o))
        .Select(o => new Blocker(o.Tag, o.Name, Distance(wanted, o), wanted.Radius + o.Radius + Margin) { Key = o.Key })
        .Where(b => b.Distance < b.Needed)
        .OrderBy(b => b.Distance - b.Needed)
        .ToList();

    /// <summary>The smallest distance between the lines and boxes of two claims.</summary>
    public static double Distance(Claim a, Claim b)
    {
        double least = double.MaxValue;
        foreach ((Vector3D from, Vector3D to) in Segments(a.Path))
        {
            foreach ((Vector3D otherFrom, Vector3D otherTo) in Segments(b.Path))
                least = Math.Min(least, SegmentDistance(from, to, otherFrom, otherTo));
            if (b.Work is { } theirs) least = Math.Min(least, SegmentToBox(from, to, theirs));
        }
        if (a.Work is not { } mine) return least;
        foreach ((Vector3D from, Vector3D to) in Segments(b.Path))
            least = Math.Min(least, SegmentToBox(from, to, mine));
        return b.Work is { } box ? Math.Min(least, BoxDistance(mine, box)) : least;
    }

    /// <summary>A path of one point is a segment of no length.</summary>
    private static IEnumerable<(Vector3D, Vector3D)> Segments(IReadOnlyList<Vector3D> path)
    {
        if (path.Count == 1) yield return (path[0], path[0]);
        for (int i = 1; i < path.Count; i++) yield return (path[i - 1], path[i]);
    }

    public static double SegmentDistance(Vector3D a, Vector3D b, Vector3D c, Vector3D d)
    {
        // The closest points are inside both segments, or one of them is an end.
        Vector3D u = b - a, v = d - c, w = a - c;
        double uu = Vector3D.Dot(u, u), uv = Vector3D.Dot(u, v), vv = Vector3D.Dot(v, v);
        double uw = Vector3D.Dot(u, w), vw = Vector3D.Dot(v, w);
        double least = Math.Min(Math.Min(PointToSegment(a, c, d), PointToSegment(b, c, d)),
            Math.Min(PointToSegment(c, a, b), PointToSegment(d, a, b)));
        double cross = uu * vv - uv * uv;
        if (cross <= 1e-9 * uu * vv) return least; // parallel or no length
        double s = (uv * vw - vv * uw) / cross, t = (uu * vw - uv * uw) / cross;
        if (s is < 0 or > 1 || t is < 0 or > 1) return least;
        return Math.Min(least, (w + u * s - v * t).Length());
    }

    private static double PointToSegment(Vector3D point, Vector3D from, Vector3D to)
    {
        Vector3D along = to - from;
        double square = Vector3D.Dot(along, along);
        double share = square <= 0 ? 0 : Math.Clamp(Vector3D.Dot(point - from, along) / square, 0, 1);
        return (point - (from + along * share)).Length();
    }

    private static double SegmentToBox(Vector3D from, Vector3D to, in WorldBox box)
    {
        int steps = Math.Max(1, (int)Math.Ceiling((to - from).Length() / BoxStep));
        double least = double.MaxValue;
        for (int i = 0; i <= steps; i++)
            least = Math.Min(least, PointToBox(from + (to - from) * ((double)i / steps), box));
        return least;
    }

    private static double PointToBox(Vector3D point, in WorldBox box) => BoxDistance(new WorldBox(point, Vector3D.Zero), box);

    /// <summary>Zero when the boxes touch or overlap.</summary>
    public static double BoxDistance(in WorldBox a, in WorldBox b)
    {
        double x = Gap(a.Centre.X - b.Centre.X, a.Size.X + b.Size.X);
        double y = Gap(a.Centre.Y - b.Centre.Y, a.Size.Y + b.Size.Y);
        double z = Gap(a.Centre.Z - b.Centre.Z, a.Size.Z + b.Size.Z);
        return Math.Sqrt(x * x + y * y + z * z);
    }

    private static double Gap(double between, double bothSizes) => Math.Max(0, Math.Abs(between) - bothSizes / 2);
}

/// <summary>
/// Miners that wait for each other, directly or in a ring, would wait for ever. Pure.
/// </summary>
internal sealed class MutualWait
{
    public const double MaxSeconds = 60;

    private readonly Dictionary<string, double> seconds = new();

    /// <param name="waiting">The keys each waiting miner waits for, by its own key.</param>
    /// <returns>The miners that have been in such a ring for <see cref="MaxSeconds"/>.</returns>
    public List<string> Update(IReadOnlyDictionary<string, IReadOnlyList<string>> waiting, double dt)
    {
        List<string> inRing = waiting.Keys.Where(tag => WaitsForItself(tag, waiting)).ToList();
        foreach (string tag in seconds.Keys.Where(t => !inRing.Contains(t)).ToList()) seconds.Remove(tag);
        foreach (string tag in inRing) seconds[tag] = seconds.GetValueOrDefault(tag) + dt;
        return inRing.Where(tag => seconds[tag] >= MaxSeconds).ToList();
    }

    public void Forget() => seconds.Clear();

    private static bool WaitsForItself(string start, IReadOnlyDictionary<string, IReadOnlyList<string>> waiting)
    {
        HashSet<string> seen = new();
        Stack<string> next = new(waiting[start]);
        while (next.Count > 0)
        {
            string tag = next.Pop();
            if (tag == start) return true;
            if (!seen.Add(tag) || !waiting.TryGetValue(tag, out IReadOnlyList<string> further)) continue;
            foreach (string one in further) next.Push(one);
        }
        return false;
    }
}
