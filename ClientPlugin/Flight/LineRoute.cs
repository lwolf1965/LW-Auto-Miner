using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The line starts the ship has been at since it left the first save point, in the order flown: each as its way from
/// that point, in world axes. The moves between them were flown, so the way back can always go along them; a straight
/// move that skips some is taken when it is clear. The list gets shorter on the way back. Pure.
/// </summary>
internal sealed class LineRoute
{
    /// <summary>Stops closer than this are the same one.</summary>
    private const float SameStop = 0.5f;

    private readonly List<Vector3> stops = new() { Vector3.Zero };

    public IReadOnlyList<Vector3> Stops => stops;

    /// <summary>The ship is at the first save point.</summary>
    public bool AtFirst => stops.Count == 1;

    /// <summary>
    /// The ship is at a line start: a known one cuts the list back to it, another one is added at the end.
    /// </summary>
    public void Arrived(Vector3 stop)
    {
        int known = stops.FindIndex(s => (s - stop).Length() < SameStop);
        if (known < 0) stops.Add(stop);
        else stops.RemoveRange(known + 1, stops.Count - known - 1);
    }

    /// <summary>
    /// The next stop on the way back: the one nearest to the first save point that <paramref name="clear"/> says a
    /// straight move reaches. Without one, the stop before this one, as the ship came from there.
    /// </summary>
    public Vector3 NextBack(Func<Vector3, bool> clear)
    {
        if (AtFirst) return stops[0];
        for (int i = 0; i < stops.Count - 2; i++)
        {
            if (clear(stops[i])) return stops[i];
        }
        return stops[^2];
    }
}
