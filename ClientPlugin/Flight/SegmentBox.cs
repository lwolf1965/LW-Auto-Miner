using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Whether a straight move runs through a box that is turned in space (a ship's bounding box). Pure.</summary>
internal static class SegmentBox
{
    /// <param name="centre">The middle of the box in the world.</param>
    /// <param name="orientation">The turn of the box.</param>
    /// <param name="half">Half the size of the box along its own axes.</param>
    public static bool Hits(Vector3D from, Vector3D to, Vector3D centre, Quaternion orientation, Vector3 half)
    {
        Quaternion inverse = Quaternion.Inverse(orientation);
        Vector3D a = Vector3D.Transform(from - centre, inverse);
        Vector3D b = Vector3D.Transform(to - centre, inverse);
        Vector3D way = b - a;
        double enter = 0, leave = 1;
        for (int axis = 0; axis < 3; axis++)
        {
            double start = Component(a, axis), step = Component(way, axis), limit = Component(half, axis);
            if (Math.Abs(step) < 1e-9)
            {
                if (Math.Abs(start) > limit) return false; // parallel to this pair of faces and outside them
                continue;
            }
            double near = (-limit - start) / step, far = (limit - start) / step;
            if (near > far) (near, far) = (far, near);
            enter = Math.Max(enter, near);
            leave = Math.Min(leave, far);
            if (enter > leave) return false;
        }
        return true;
    }

    private static double Component(Vector3D v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    private static double Component(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;
}
