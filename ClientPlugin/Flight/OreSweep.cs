using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The space the remove cut is in now and will be in over the next metres: a ball moved along a line. Pure maths
/// (only vector types from the game).
/// </summary>
internal static class OreSweep
{
    public static bool Contains(Vector3D point, Vector3D from, Vector3D to, double radius)
    {
        Vector3D path = to - from;
        double lengthSquared = Vector3D.Dot(path, path);
        double share = lengthSquared > 0 ? Math.Clamp(Vector3D.Dot(point - from, path) / lengthSquared, 0, 1) : 0;
        return (point - (from + path * share)).Length() <= radius;
    }
}
