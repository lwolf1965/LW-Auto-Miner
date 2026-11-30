using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Record;

/// <summary>Evenly spread directions on a sphere (a Fibonacci spiral), the same on every run.</summary>
internal static class RayDirections
{
    private static readonly double GoldenAngle = Math.PI * (3 - Math.Sqrt(5));

    public static Vector3 Get(int index, int count)
    {
        double y = 1 - 2 * (index + 0.5) / count;
        double ring = Math.Sqrt(1 - y * y);
        double angle = index * GoldenAngle;
        return new Vector3((float)(ring * Math.Cos(angle)), (float)y, (float)(ring * Math.Sin(angle)));
    }
}
