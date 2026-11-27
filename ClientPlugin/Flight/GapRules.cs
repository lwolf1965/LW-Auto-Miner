using System;

namespace ClientPlugin.Flight;

/// <summary>
/// The rules for a gap between two rocks and for the speed of a stretch that crosses it. Pure maths.
/// </summary>
internal static class GapRules
{
    /// <summary>
    /// True for a point in the space the ship box would fly through: from the front of the box to
    /// <paramref name="range"/> metres ahead, as wide and high as the box plus a margin. The three first values are
    /// metres from the box centre along the flight line and along the two side axes of the ship.
    /// </summary>
    public static bool InPath(double along, double sideA, double sideB, double front, double range,
        double halfA, double halfB, double margin) =>
        along >= front && along <= front + range &&
        Math.Abs(sideA) <= halfA + margin && Math.Abs(sideB) <= halfB + margin;

    /// <summary>The nearer of two distances, either of which may be missing.</summary>
    public static double? Nearer(double? a, double? b) => a is null ? b : b is null ? a : Math.Min(a.Value, b.Value);

    /// <summary>
    /// The speed limit at a place on a stretch: slow over the first metres (the ship is still in its tunnel), and slow
    /// while a loose item that was seen ahead has not been passed.
    /// </summary>
    public static double SpeedCap(double cap, double along, double slowDistance, double slowCap,
        double? looseUntil, double looseCap)
    {
        if (along < slowDistance) cap = Math.Min(cap, slowCap);
        if (looseUntil is { } until && along < until) cap = Math.Min(cap, looseCap);
        return cap;
    }
}
