using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Collect through empty space: how far the ship can go straight before it has to circle, and how fast. Pure maths
/// (only vector types from the game).
/// </summary>
internal static class ReachRules
{
    /// <summary>
    /// How far a ball can move along the unit vector <paramref name="direction"/> until it touches a point,
    /// <paramref name="toPoint"/> being the way from its centre to the point. 0: it holds the point now. Null: it never
    /// touches it (to the side of the path, or behind).
    /// </summary>
    public static double? Touch(Vector3D toPoint, Vector3D direction, double radius)
    {
        double along = Vector3D.Dot(toPoint, direction);
        double asideSquared = Vector3D.Dot(toPoint, toPoint) - along * along;
        double room = radius * radius - asideSquared;
        if (room < 0) return null;
        double half = Math.Sqrt(room);
        return along + half < 0 ? null : Math.Max(0, along - half);
    }

    /// <summary>
    /// The speed with <paramref name="clear"/> m of empty space ahead: <paramref name="fast"/>, braking so that
    /// <paramref name="slow"/> is reached <paramref name="stopShort"/> m before the material.
    /// </summary>
    public static double Speed(double clear, double stopShort, double slow, double fast, double braking) =>
        clear <= stopShort ? slow : Math.Min(fast, Math.Sqrt(slow * slow + 2 * braking * (clear - stopShort)));
}
