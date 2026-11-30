using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The drill stretch from the stop point to the far side of the ore box, in metres. <c>BoxNear</c>, <c>BoxFar</c>:
/// where the drill line enters and leaves the box, from the ship box centre. <c>CollectReach</c>: how far a collect cut
/// goes ahead of that centre. <c>Length</c>: how far the ship has to move.
/// </summary>
internal readonly record struct DrillPlan(double BoxNear, double BoxFar, double CollectReach, double Length)
{
    /// <summary>
    /// The stretch ends when the front of the collect cut reaches the far side. False when it is already there.
    /// </summary>
    public static bool TryMake(double boxNear, double boxFar, double collectReach, out DrillPlan plan)
    {
        plan = new DrillPlan(boxNear, boxFar, collectReach, boxFar - collectReach);
        return plan.Length > 0;
    }

    /// <summary>
    /// Where the line from <paramref name="origin"/> along the unit vector <paramref name="direction"/> enters and
    /// leaves a box given by its centre and size on the world axes. A start inside the box gives a negative entry.
    /// False when the line misses the box or the box is behind.
    /// </summary>
    public static bool TryCrossBox(Vector3D origin, Vector3D direction, Vector3D centre, Vector3D size,
        out double near, out double far)
    {
        near = double.NegativeInfinity;
        far = double.PositiveInfinity;
        Vector3D toCentre = centre - origin;
        return Slab(toCentre.X, size.X / 2, direction.X, ref near, ref far) &&
               Slab(toCentre.Y, size.Y / 2, direction.Y, ref near, ref far) &&
               Slab(toCentre.Z, size.Z / 2, direction.Z, ref near, ref far) &&
               far >= Math.Max(0, near);
    }

    private static bool Slab(double centre, double half, double direction, ref double near, ref double far)
    {
        if (Math.Abs(direction) < 1e-9) return Math.Abs(centre) <= half;
        double a = (centre - half) / direction;
        double b = (centre + half) / direction;
        near = Math.Max(near, Math.Min(a, b));
        far = Math.Min(far, Math.Max(a, b));
        return near <= far;
    }
}
