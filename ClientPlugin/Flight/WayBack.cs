using System;
using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>
/// The way back through the corners of the way out, when the straight way home is blocked. Pure. The way out was flown
/// before, so only the first stretch, from the miner to a corner, has to be looked at.
/// </summary>
internal static class WayBack
{
    /// <summary>
    /// The first corner in <paramref name="back"/> (newest first) that the miner can fly to straight, or -1. The newest
    /// is tried first: it is the nearest to the miner along the way, and the way from it to home is the shortest.
    /// </summary>
    public static int FirstClear<T>(IReadOnlyList<T> back, Func<T, bool> clear)
    {
        for (int i = 0; i < back.Count; i++)
            if (clear(back[i])) return i;
        return -1;
    }

    /// <summary>The corners from index <paramref name="first"/> on: the route home.</summary>
    public static T[] Route<T>(IReadOnlyList<T> back, int first)
    {
        T[] route = new T[back.Count - first];
        for (int i = 0; i < route.Length; i++) route[i] = back[first + i];
        return route;
    }
}
