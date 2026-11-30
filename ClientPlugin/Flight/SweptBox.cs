using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The space a box passes through when it moves straight without turning. All in the box's own axes, from its middle at
/// the start. Pure maths (only vector types from the game).
/// </summary>
internal readonly record struct SweptBox(Vector3D Half, Vector3D Move)
{
    /// <summary>
    /// How much of the move is done when the box first reaches the point, 0 to 1; 0 for a point inside it at the start.
    /// Null: the box never reaches it.
    /// </summary>
    public double? FirstReach(Vector3D point)
    {
        double from = 0, to = 1;
        bool reached = Narrow(point.X, Half.X, Move.X, ref from, ref to) &&
                       Narrow(point.Y, Half.Y, Move.Y, ref from, ref to) &&
                       Narrow(point.Z, Half.Z, Move.Z, ref from, ref to);
        return reached ? from : null;
    }

    /// <summary>Narrows from..to to the shares of the move at which the box covers the point on one axis.</summary>
    private static bool Narrow(double point, double half, double move, ref double from, ref double to)
    {
        if (Math.Abs(move) < 1e-9) return Math.Abs(point) <= half;
        double a = (point - half) / move;
        double b = (point + half) / move;
        from = Math.Max(from, Math.Min(a, b));
        to = Math.Min(to, Math.Max(a, b));
        return from <= to;
    }
}
