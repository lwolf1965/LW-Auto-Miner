using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>How to turn a ship from one full orientation (roll included) to another. Pure maths.</summary>
internal static class Attitude
{
    /// <summary>
    /// The shortest turn from <paramref name="current"/> to <paramref name="wanted"/>: its axis in world axes and its
    /// angle in radians, 0 to a half turn.
    /// </summary>
    /// <summary>The orientation after a roll of <paramref name="degrees"/> around the ship's own nose axis; the nose keeps its world direction.</summary>
    public static Quaternion RollAboutNose(Quaternion current, Vector3 nose, double degrees) =>
        Quaternion.Normalize(current * Quaternion.CreateFromAxisAngle(nose, (float)(degrees * Math.PI / 180)));

    public static (Vector3 Axis, double Radians) Error(Quaternion current, Quaternion wanted)
    {
        // The turn that is applied after "current" to reach "wanted".
        Quaternion turn = Quaternion.Normalize(wanted * Quaternion.Inverse(current));
        // Both signs are the same rotation; the one with w >= 0 is the short way.
        float sign = turn.W < 0 ? -1f : 1f;
        Vector3 axis = new Vector3(turn.X, turn.Y, turn.Z) * sign;
        float length = axis.Length();
        if (length < 1e-7f) return (Vector3.Zero, 0);
        return (axis / length, 2 * Math.Atan2(length, turn.W * sign));
    }

    /// <summary>
    /// The turn speed (rad/s, ship axes) towards <paramref name="wanted"/>: <paramref name="gain"/> per radian left, at
    /// most <paramref name="maxRate"/>.
    /// </summary>
    public static Vector3 LocalRate(Quaternion current, Quaternion wanted, double gain, double maxRate)
    {
        (Vector3 axis, double radians) = Error(current, wanted);
        return Vector3.Transform(axis * (float)Math.Min(maxRate, gain * radians), Quaternion.Inverse(current));
    }
}
