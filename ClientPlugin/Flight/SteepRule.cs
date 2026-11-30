using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// In gravity, flying nose first up or down a slope, only the thrusters ahead and back hold the part of the weight
/// that pulls along the ship. Pure maths.
/// </summary>
internal static class SteepRule
{
    /// <summary>
    /// The steepest nose angle, in degrees, at which the weaker of ahead and back thrust still holds the full ship with
    /// <see cref="ThrustRules.SpareLiftShare"/> of it spare.
    /// </summary>
    public static double MaxDegrees(double ahead, double back, double fullMass, double gravity)
    {
        double part = (1 - ThrustRules.SpareLiftShare) * Math.Min(ahead, back) / (fullMass * gravity);
        return part >= 1 ? 90 : Math.Asin(Math.Max(0, part)) * 180 / Math.PI;
    }

    /// <summary>The angle between a flight direction and level, in degrees. Both in the same axes.</summary>
    public static double SlopeDegrees(Vector3 way, Vector3 gravity)
    {
        double lengths = (double)way.Length() * gravity.Length();
        if (!(lengths > 0)) return 0;
        return Math.Asin(Math.Min(1, Math.Abs(Vector3.Dot(way, gravity)) / lengths)) * 180 / Math.PI;
    }
}
