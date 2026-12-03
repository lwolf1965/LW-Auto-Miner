using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The nose circle: the nose is held at a small angle to the drill line and that angle goes round the line, while
/// the ship creeps forward. Pure maths (only vector types from the game).
/// </summary>
internal static class CircleMath
{
    /// <summary>The cone angle now: it opens evenly at the start, so the ship is not jerked.</summary>
    public static double Cone(double seconds, double fullCone, double openSeconds) =>
        fullCone * Math.Clamp(seconds / openSeconds, 0, 1);

    /// <summary>
    /// The creep speed along the line: <paramref name="factor"/> times <paramref name="speed"/> for
    /// <paramref name="pushSeconds"/> after every quarter turn, else <paramref name="speed"/>. No push while the cone
    /// opens (before the first quarter turn).
    /// </summary>
    public static double ForwardSpeed(double seconds, double speed, double factor, double turnSeconds, double pushSeconds)
    {
        double quarter = turnSeconds / 4;
        if (seconds < quarter) return speed;
        return seconds % quarter < pushSeconds ? speed * factor : speed;
    }

    /// <summary>
    /// The wanted orientation: <paramref name="straight"/> (nose along the line) tipped by <paramref name="cone"/>
    /// radians about an axis across the nose. <paramref name="phase"/> turns that axis round the line.
    /// </summary>
    public static Quaternion Wanted(Quaternion straight, Vector3 noseAxis, double cone, double phase)
    {
        (Vector3 a, Vector3 b) = ShipAxes.SideAxes(noseAxis);
        Vector3 across = Vector3.Transform(a, straight) * (float)Math.Cos(phase) +
                     Vector3.Transform(b, straight) * (float)Math.Sin(phase);
        return Quaternion.CreateFromAxisAngle(Vector3.Normalize(across), (float)cone) * straight;
    }

    public static double DegreesBetween(Vector3 a, Vector3 b) =>
        Math.Atan2(Vector3.Cross(a, b).Length(), Vector3.Dot(a, b)) * 180 / Math.PI;

    /// <summary>
    /// The acceleration (world axes, m/s2) that brings the ship to creep along the line and back onto it.
    /// <paramref name="offLine"/> is the way from the line to the ship.
    /// </summary>
    public static Vector3 Acceleration(Vector3 line, Vector3 offLine, Vector3 velocity, double forwardSpeed,
        double backSpeedLimit, double maxAcceleration)
    {
        Vector3 back = offLine * -1f; // 1/s: wanted speed back = distance off the line
        float backLength = back.Length();
        if (backLength > backSpeedLimit) back *= (float)(backSpeedLimit / backLength);
        Vector3 wanted = (line * (float)forwardSpeed + back - velocity) * (float)FlightLimits.SpeedGain;
        float length = wanted.Length();
        return length > maxAcceleration ? wanted * (float)(maxAcceleration / length) : wanted;
    }
}
