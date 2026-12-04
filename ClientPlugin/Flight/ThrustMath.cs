using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Thrust along a direction in ship axes that may be slanted. <c>positive</c>, <c>negative</c>: the largest thrust the
/// ship has towards each grid axis and its opposite, in newtons. For a grid axis everything is as for that axis alone.
/// Pure maths (only vector types from the game).
/// </summary>
internal static class ThrustMath
{
    /// <summary>
    /// The largest force along the unit vector <paramref name="axis"/> without turning it: the weakest of its parts
    /// sets it. Zero when a part has no thrust.
    /// </summary>
    public static double Along(Vector3 positive, Vector3 negative, Vector3 axis)
    {
        double along = double.PositiveInfinity;
        for (int i = 0; i < 3; i++)
        {
            double part = Part(axis, i);
            if (part == 0) continue;
            along = Math.Min(along, Towards(positive, negative, i, part) / Math.Abs(part));
        }
        return double.IsPositiveInfinity(along) ? 0 : along;
    }

    /// <summary>
    /// The movement input that gives a force along <paramref name="axis"/> (against it for a negative share).
    /// <paramref name="share"/>: of the thrust <see cref="Along"/> gives that way. Each grid axis gets its own input,
    /// as their thrusters differ.
    /// </summary>
    public static Vector3 Input(Vector3 positive, Vector3 negative, Vector3 axis, float share)
    {
        double along = Along(positive, negative, share >= 0 ? axis : -axis);
        return new Vector3(InputOf(0), InputOf(1), InputOf(2));

        float InputOf(int i)
        {
            double part = Part(axis, i);
            if (part == 0 || share == 0) return 0;
            double thrust = Towards(positive, negative, i, part * share);
            return thrust > 0 ? (float)(share * part * (along / thrust)) : 0;
        }
    }

    /// <summary>
    /// The movement input for a force in newtons in ship axes, each grid axis on its own, no more than
    /// <see cref="FlightLimits.MaxInput"/>. Every axis gets at least <see cref="FlightLimits.MinInput"/>: an axis with
    /// less is braked by the dampeners, which a turning ship cannot use. An axis without force takes its sign from
    /// <paramref name="moving"/>. False when a needed direction has no thrust.
    /// </summary>
    public static bool TryDrive(Vector3 positive, Vector3 negative, Vector3 force, Vector3 moving, out Vector3 input, double mass = 0)
    {
        bool possible = true;
        input = new Vector3(InputOf(0), InputOf(1), InputOf(2));
        return possible;

        float InputOf(int i)
        {
            double wanted = Part(force, i);
            double sign = wanted != 0 ? wanted : Part(moving, i);
            if (sign == 0) sign = 1;
            double thrust = Towards(positive, negative, i, sign);
            if (!(thrust > 0))
            {
                possible = false;
                return 0;
            }
            double share = Math.Min(FlightLimits.InputCap(mass, thrust), Math.Abs(wanted) / thrust);
            return (float)Math.CopySign(Math.Max(share, FlightLimits.MinInput), sign);
        }
    }

    private static double Part(Vector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;

    private static double Towards(Vector3 positive, Vector3 negative, int i, double sign) =>
        Part(sign > 0 ? positive : negative, i);
}
