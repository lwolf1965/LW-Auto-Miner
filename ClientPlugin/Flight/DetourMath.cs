using System;
using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>What <see cref="DetourMath.Plan"/> found.</summary>
internal enum DetourKind
{
    /// <summary>The straight way does not cross the box.</summary>
    Clear,

    /// <summary>The straight way crosses the box: fly to the waypoint first.</summary>
    Around,

    /// <summary>A way end is inside the box, or no waypoint is free: no plan, the straight way stays.</summary>
    NoWay,
}

/// <param name="Ways">All the ways round the box that cross it nowhere, the shortest first (the first is <c>Waypoints</c>).</param>
internal readonly record struct DetourResult(DetourKind Kind, Vector3D[] Waypoints, double Margin,
    IReadOnlyList<Vector3D[]> Ways = null)
{
    public static readonly DetourResult Straight = new(DetourKind.Clear, System.Array.Empty<Vector3D>(), 0);
}

/// <summary>
/// The way around a box (the mother ship's), in the axes of the box. Pure maths: the box is a plain axis-aligned
/// box, so a ship that is not box shaped is given room it does not need, never less.
/// </summary>
internal static class DetourMath
{
    /// <summary>Tried from the widest: the ship box of the miner and some room.</summary>
    private static readonly double[] Margins = { 15, 8, 3 };

    /// <summary>The waypoint lies this much further out than the margin, so the way to it does not graze the box.</summary>
    private const double WaypointExtra = 4;

    public static DetourResult Plan(Vector3D from, Vector3D to, Vector3D min, Vector3D max)
    {
        foreach (double margin in Margins)
        {
            Vector3D lo = Shift(min, -margin), hi = Shift(max, margin);
            if (Inside(from, lo, hi) || Inside(to, lo, hi)) continue;
            if (!Crosses(from, to, lo, hi)) return DetourResult.Straight;
            List<Vector3D[]> ways = Ways(from, to, Shift(min, -margin - WaypointExtra),
                Shift(max, margin + WaypointExtra), lo, hi);
            return ways.Count > 0
                ? new DetourResult(DetourKind.Around, ways[0], margin, ways)
                : new DetourResult(DetourKind.NoWay, System.Array.Empty<Vector3D>(), margin);
        }
        return new DetourResult(DetourKind.NoWay, System.Array.Empty<Vector3D>(), 0);
    }

    /// <summary>The most ways <see cref="Ways"/> gives back.</summary>
    public const int MaxWays = 8;

    /// <summary>
    /// The ways over one of the corners and edge middles of the wide box that cross the narrow one nowhere, the shortest
    /// first; when no single point does, the ways over two of them. Two are needed when the miner and the goal are on
    /// opposite sides of a long box. Empty when there is none. The other side of the box is a way too: the rock may
    /// close the shortest one.
    /// </summary>
    private static List<Vector3D[]> Ways(Vector3D from, Vector3D to, Vector3D wideLo, Vector3D wideHi, Vector3D lo, Vector3D hi)
    {
        List<Vector3D> points = new(Candidates(wideLo, wideHi));
        List<(double Length, Vector3D[] Way)> found = new();
        foreach (Vector3D one in points)
        {
            if (Crosses(from, one, lo, hi) || Crosses(one, to, lo, hi)) continue;
            found.Add((Vector3D.Distance(from, one) + Vector3D.Distance(one, to), new[] { one }));
        }
        if (found.Count == 0)
        {
            foreach (Vector3D first in points)
            {
                if (Crosses(from, first, lo, hi)) continue;
                foreach (Vector3D second in points)
                {
                    if (Crosses(first, second, lo, hi) || Crosses(second, to, lo, hi)) continue;
                    found.Add((Vector3D.Distance(from, first) + Vector3D.Distance(first, second) + Vector3D.Distance(second, to),
                        new[] { first, second }));
                }
            }
        }
        List<Vector3D[]> ways = new();
        foreach (var entry in found.OrderBy(f => f.Length)) // stable: equal lengths keep the order of the candidates
        {
            if (ways.Count == MaxWays) break;
            ways.Add(entry.Way);
        }
        return ways;
    }

    private static IEnumerable<Vector3D> Candidates(Vector3D lo, Vector3D hi)
    {
        double[] x = { lo.X, (lo.X + hi.X) / 2, hi.X };
        double[] y = { lo.Y, (lo.Y + hi.Y) / 2, hi.Y };
        double[] z = { lo.Z, (lo.Z + hi.Z) / 2, hi.Z };
        foreach (double cx in x)
        foreach (double cy in y)
        foreach (double cz in z)
        {
            // corners (all three at an end) and edge middles (two at an end); the middle of a face or the box is inside
            int ends = (cx != x[1] ? 1 : 0) + (cy != y[1] ? 1 : 0) + (cz != z[1] ? 1 : 0);
            if (ends >= 2) yield return new Vector3D(cx, cy, cz);
        }
    }

    /// <summary>The point lies in the box, widened by <paramref name="margin"/> on every side.</summary>
    public static bool Contains(Vector3D point, Vector3D min, Vector3D max, double margin) =>
        Inside(point, Shift(min, -margin), Shift(max, margin));

    private static Vector3D Shift(Vector3D point, double by) => new(point.X + by, point.Y + by, point.Z + by);

    private static bool Inside(Vector3D p, Vector3D lo, Vector3D hi) =>
        p.X > lo.X && p.X < hi.X && p.Y > lo.Y && p.Y < hi.Y && p.Z > lo.Z && p.Z < hi.Z;

    /// <summary>The segment from a to b passes through the box (slab test).</summary>
    public static bool Crosses(Vector3D a, Vector3D b, Vector3D lo, Vector3D hi)
    {
        double enter = 0, leave = 1;
        return Slab(a.X, b.X - a.X, lo.X, hi.X, ref enter, ref leave) &&
               Slab(a.Y, b.Y - a.Y, lo.Y, hi.Y, ref enter, ref leave) &&
               Slab(a.Z, b.Z - a.Z, lo.Z, hi.Z, ref enter, ref leave);
    }

    private static bool Slab(double start, double move, double lo, double hi, ref double enter, ref double leave)
    {
        if (Math.Abs(move) < 1e-12) return start > lo && start < hi;
        double t1 = (lo - start) / move, t2 = (hi - start) / move;
        if (t1 > t2) (t1, t2) = (t2, t1);
        enter = Math.Max(enter, t1);
        leave = Math.Min(leave, t2);
        return enter < leave;
    }
}
