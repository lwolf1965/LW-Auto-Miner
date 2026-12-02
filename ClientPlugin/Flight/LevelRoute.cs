using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The way of a miner with its drills down, in gravity: straight up, then level to above the goal. The ship stays level
/// all the way. The terrain is not read. All ways are in world axes, from where the ship is. Pure maths.
/// </summary>
internal static class LevelRoute
{
    /// <summary>
    /// How far up to the cruise height: <paramref name="above"/> over the higher of dock and ore point. Never down.
    /// </summary>
    public static double Climb(Vector3 dockWay, Vector3 oreWay, Vector3 up, double above) =>
        Math.Max(0, Math.Max(Vector3.Dot(dockWay, up), Vector3.Dot(oreWay, up)) + above);

    /// <summary>The level part of a way.</summary>
    public static Vector3 Across(Vector3 way, Vector3 up) => way - up * Vector3.Dot(way, up);

    /// <summary>
    /// The rotation with the drills straight down and the cockpit looking the way of <paramref name="heading"/>. Without
    /// a level part in the heading the yaw stays as it is.
    /// </summary>
    /// <param name="current">The ship's rotation now.</param>
    /// <param name="drills">Grid axis.</param>
    /// <param name="front">Grid axis, across the drills.</param>
    /// <param name="down">Unit vector, world axes.</param>
    /// <param name="heading">World axes; only its level part counts.</param>
    public static Quaternion Level(Quaternion current, Vector3 drills, Vector3 front, Vector3 down, Vector3 heading)
    {
        // First the drills down, the shortest way; then a turn about the vertical.
        Vector3 now = Vector3.Normalize(Vector3.Transform(drills, current));
        Vector3 axis = Vector3.Cross(now, down);
        float sine = axis.Length();
        float cosine = Vector3.Dot(now, down);
        Quaternion level = current;
        if (sine > 1e-6f)
            level = Quaternion.Normalize(
                Quaternion.CreateFromAxisAngle(axis / sine, (float)Math.Atan2(sine, cosine)) * current);
        else if (cosine < 0) // upside down: roll over the cockpit's front
            level = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(
                Vector3.Normalize(Vector3.Transform(front, current)), (float)Math.PI) * current);

        Vector3 up = -down;
        Vector3 wanted = Across(heading, up);
        Vector3 faces = Across(Vector3.Transform(front, level), up);
        if (wanted.Length() < 1e-3f || faces.Length() < 1e-3f) return level;
        double yaw = Math.Atan2(Vector3.Dot(Vector3.Cross(faces, wanted), up), Vector3.Dot(faces, wanted));
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(up, (float)yaw) * level);
    }
}
