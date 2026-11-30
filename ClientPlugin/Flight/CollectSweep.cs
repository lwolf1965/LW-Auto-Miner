using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The space the collect cuts can reach on the rest of the drill line: each cut, at every place the nose circle puts it
/// across the line, moved along the line. Pure maths (only vector types from the game).
/// </summary>
internal static class CollectSweep
{
    private const int Phases = 12;

    /// <summary>
    /// Where a cut is across the line (<c>Across</c>, from the line) and along it (<c>Along</c>, ahead of the ship) when
    /// the ship is straight, and at each step of the nose circle. <paramref name="cut"/>: from the ship's position to
    /// the cut centre, in ship axes.
    /// </summary>
    public static IEnumerable<(Vector3 Across, double Along)> Places(Vector3 cut, Quaternion straight, Vector3 noseAxis,
        Vector3 line, double cone)
    {
        yield return Split(Vector3.Transform(cut, straight), line);
        for (int i = 0; i < Phases; i++)
        {
            Quaternion wanted = CircleMath.Wanted(straight, noseAxis, cone, 2 * Math.PI * i / Phases);
            yield return Split(Vector3.Transform(cut, wanted), line);
        }
    }

    private static (Vector3, double) Split(Vector3 offset, Vector3 line)
    {
        float along = Vector3.Dot(offset, line);
        return (offset - line * along, along);
    }

    /// <summary>
    /// How far along the line <paramref name="point"/> is, if one of the cuts passes over it between
    /// <paramref name="from"/> and <paramref name="to"/>; else null. All in one unit; <paramref name="unit"/> is the
    /// line's direction with length 1.
    /// </summary>
    public static double? Along(Vector3D point, Vector3D lineStart, Vector3D unit, IReadOnlyList<Vector3D> across,
        double radius, double from, double to)
    {
        Vector3D offset = point - lineStart;
        double along = Vector3D.Dot(offset, unit);
        if (along < from || along > to) return null;
        Vector3D side = offset - unit * along;
        foreach (Vector3D place in across)
            if ((side - place).Length() <= radius) return along;
        return null;
    }
}
