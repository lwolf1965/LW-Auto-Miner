using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// A way through free space for a ship that cannot fly straight to where it is going: back off a long way in a direction
/// where there is room, and then straight on; when that is still blocked, one more corner sideways. Pure: what is
/// clear is decided by the caller (<c>clear</c>), so the search serves the miner's way home, the planner's flights to a
/// build place and the tests alike. It runs one check at a time, so the caller can spread it over several ticks.
/// </summary>
internal static class FreeWay
{
    /// <summary>
    /// Looks for the corners of a way from <paramref name="from"/> to <paramref name="to"/>, every move between two
    /// of them clear. Yields null after every check made (so the caller may stop for now), then the corners (the last
    /// one is <paramref name="to"/>) when there is a way, and ends. Ends without a result when there is none, or when
    /// <paramref name="budget"/> checks were made.
    /// </summary>
    /// <param name="retreats">Unit directions to back off in, the best one first.</param>
    /// <param name="distances">How far to back off, shortest first, in m.</param>
    /// <param name="clear">True when a ship can fly the straight move from the first place to the second.</param>
    public static IEnumerable<Vector3D[]> Search(Vector3D from, Vector3D to, IReadOnlyList<Vector3> retreats,
        IReadOnlyList<double> distances, Func<Vector3D, Vector3D, bool> clear, int budget)
    {
        int checks = 0;
        bool Check(Vector3D a, Vector3D b)
        {
            checks++;
            return clear(a, b);
        }

        if (Check(from, to))
        {
            yield return new[] { to };
            yield break;
        }
        yield return null;

        // Backing off in a direction that is blocked at one distance is blocked farther on too.
        bool[] open = new bool[retreats.Count];
        Array.Fill(open, true);
        List<(Vector3D Place, int Direction)> reached = new();

        foreach (double distance in distances)
        for (int r = 0; r < retreats.Count; r++)
        {
            if (!open[r]) continue;
            if (checks >= budget) yield break;
            Vector3D place = from + (Vector3D)(retreats[r] * (float)distance);
            if (!Check(from, place))
            {
                open[r] = false;
                yield return null;
                continue;
            }
            if (Check(place, to))
            {
                yield return new[] { place, to };
                yield break;
            }
            reached.Add((place, r));
            yield return null;
        }

        // One more corner, sideways of the way back: the way home may lie round the rock.
        foreach ((Vector3D place, int direction) in reached)
        foreach (double side in distances)
        for (int s = 0; s < retreats.Count; s++)
        {
            if (Math.Abs(Vector3.Dot(retreats[s], retreats[direction])) > 0.5f) continue;
            if (checks >= budget) yield break;
            Vector3D corner = place + (Vector3D)(retreats[s] * (float)side);
            if (Check(place, corner) && Check(corner, to))
            {
                yield return new[] { place, corner, to };
                yield break;
            }
            yield return null;
        }
    }

    /// <summary>The result of <see cref="Search"/> run to its end at once; null when there is no way.</summary>
    public static Vector3D[] Find(Vector3D from, Vector3D to, IReadOnlyList<Vector3> retreats,
        IReadOnlyList<double> distances, Func<Vector3D, Vector3D, bool> clear, int budget)
    {
        foreach (Vector3D[] way in Search(from, to, retreats, distances, clear, budget))
            if (way != null) return way;
        return null;
    }
}
