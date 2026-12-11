using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Which places of the way out are worth keeping for the way back. Pure.</summary>
internal static class WayTrack
{
    /// <summary>
    /// The index of the place in <paramref name="trail"/> that lies farthest off the straight line from
    /// <paramref name="start"/> to <paramref name="end"/>, when that is more than <paramref name="limit"/> metres; else -1.
    /// That place is a bend of the way: a detour, a drift.
    /// </summary>
    public static int Bend(Vector3 start, IReadOnlyList<Vector3> trail, Vector3 end, double limit)
    {
        int worst = -1;
        double worstDistance = limit;
        for (int i = 0; i < trail.Count; i++)
        {
            double distance = OffLine(start, end, trail[i]);
            if (distance <= worstDistance) continue;
            worst = i;
            worstDistance = distance;
        }
        return worst;
    }

    /// <summary>Distance of <paramref name="point"/> from the segment <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static double OffLine(Vector3 a, Vector3 b, Vector3 point)
    {
        Vector3 line = b - a;
        float lengthSquared = line.LengthSquared();
        if (lengthSquared < 1e-6f) return (point - a).Length();
        float along = System.Math.Clamp(Vector3.Dot(point - a, line) / lengthSquared, 0f, 1f);
        return (point - (a + line * along)).Length();
    }

    /// <summary>
    /// The way without corners that lie closer than <paramref name="minimum"/> to the one before (saved ways of M2, 11 Dec,
    /// had six corners 0.0 m apart from tries that did not move).
    /// </summary>
    public static List<Vector3> Apart(IEnumerable<Vector3> way, double minimum = 1)
    {
        List<Vector3> kept = new();
        foreach (Vector3 corner in way)
            if (kept.Count == 0 || (corner - kept[^1]).Length() >= minimum) kept.Add(corner);
        return kept;
    }

    /// <summary>
    /// Drops corners until <paramref name="kept"/> are left: each time the one whose loss changes the way least (the most
    /// straight one). The first corner, nearest the dock, and the newest always stay.
    /// </summary>
    public static void Thin(List<Vector3> way, int kept)
    {
        while (way.Count > kept && way.Count > 2)
        {
            int least = 1;
            double smallest = double.MaxValue;
            for (int i = 1; i < way.Count - 1; i++)
            {
                double change = OffLine(way[i - 1], way[i + 1], way[i]);
                if (change >= smallest) continue;
                least = i;
                smallest = change;
            }
            way.RemoveAt(least);
        }
    }
}
