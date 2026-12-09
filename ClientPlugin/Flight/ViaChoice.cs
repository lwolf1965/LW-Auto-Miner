using System;
using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>Which distance a move to another line backs out along its line before it goes across. Pure.</summary>
internal static class ViaChoice
{
    /// <summary>
    /// The first distance of <paramref name="backs"/> (shortest first) at which backing out, the move across and the
    /// move in again are all clear; null when there is none. When backing out itself is blocked at a distance, longer
    /// ones are blocked too and are not tried.
    /// </summary>
    public static double? Shortest(IReadOnlyList<double> backs, Func<double, bool> backClear,
        Func<double, bool> acrossClear, Func<double, bool> inClear)
    {
        foreach (double back in backs)
        {
            if (!backClear(back)) return null;
            if (acrossClear(back) && inClear(back)) return back;
        }
        return null;
    }
}
