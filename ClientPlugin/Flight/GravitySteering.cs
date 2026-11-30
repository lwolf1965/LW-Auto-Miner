using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// How the game moves a ship in gravity with the dampeners on (ThrustComponent, ComputeThrust), each grid axis on its
/// own. The game holds the ship against gravity itself with the force <c>hold</c> (mass x gravity, pointing up). An
/// input the same way gives that share of the thrust left over. An input the other way takes that share off the hold
/// and adds the same share of "thrust that way + the hold that is left". So a ship goes down without any thruster
/// pointing down. In no gravity both are plain "input x thrust". Pure maths.
///
/// The flight code works with "steering thrust": the force that its largest input can really give, as if it grew
/// evenly with the input. It plans and adds inputs with that, and <see cref="GameInput"/> turns the result into what
/// the game must get.
/// </summary>
internal static class GravitySteering
{
    /// <summary>The least steering thrust of an axis whose thrust is nearly all used to hold: no division by zero.</summary>
    private const double SpareFloor = 0.01;

    /// <summary>Thrust per grid axis, towards + and towards -, in newtons.</summary>
    public readonly record struct Thrust(Vector3 Positive, Vector3 Negative);

    /// <param name="raw">What the thrusters give.</param>
    /// <param name="hold">In grid axes, N; zero in no gravity.</param>
    public static Thrust Steering(in Thrust raw, Vector3 hold) => new(
        new Vector3(Toward(raw.Positive.X, raw.Negative.X, hold.X), Toward(raw.Positive.Y, raw.Negative.Y, hold.Y),
            Toward(raw.Positive.Z, raw.Negative.Z, hold.Z)),
        new Vector3(Toward(raw.Negative.X, raw.Positive.X, -hold.X), Toward(raw.Negative.Y, raw.Positive.Y, -hold.Y),
            Toward(raw.Negative.Z, raw.Positive.Z, -hold.Z)));

    /// <summary>
    /// The force beyond the hold that the input <paramref name="share"/> (0 to 1) against the hold gives, N.
    /// </summary>
    public static double ForceAgainstHold(double share, double hold, double thrust) =>
        hold * share * (2 - share) + thrust * share;

    /// <summary>
    /// The game input for an input in steering thrust. An axis that is not dead stays above the dampeners' limit.
    /// </summary>
    public static Vector3 GameInput(Vector3 input, in Thrust raw, Vector3 hold)
    {
        Thrust steering = Steering(raw, hold);
        return new Vector3(
            Axis(input.X, hold.X, steering.Positive.X, steering.Negative.X, raw.Positive.X, raw.Negative.X),
            Axis(input.Y, hold.Y, steering.Positive.Y, steering.Negative.Y, raw.Positive.Y, raw.Negative.Y),
            Axis(input.Z, hold.Z, steering.Positive.Z, steering.Negative.Z, raw.Positive.Z, raw.Negative.Z));
    }

    /// <summary>The steering thrust one way; <paramref name="hold"/> positive when the hold points that way.</summary>
    private static float Toward(float thrust, float opposite, float hold)
    {
        if (hold > 0) return (float)Math.Max(thrust - hold, SpareFloor * thrust);
        if (hold < 0)
            return (float)(ForceAgainstHold(FlightLimits.MaxInput, -hold, thrust) / FlightLimits.MaxInput);
        return thrust;
    }

    private static float Axis(float input, float hold, float steeringPositive, float steeringNegative,
        float rawPositive, float rawNegative)
    {
        // With no hold against it, and at the dampeners' limit or below, the input is the game's already.
        if ((double)input * hold >= 0 || Math.Abs(input) <= FlightLimits.MinInput) return input;
        double share = Math.Abs(input);
        double force = share * (input > 0 ? steeringPositive : steeringNegative);
        double thrust = input > 0 ? rawPositive : rawNegative;
        double result = ShareAgainstHold(force, Math.Abs(hold), thrust);
        return (float)Math.CopySign(Math.Max(result, FlightLimits.MinInput), input);
    }

    /// <summary>The input against the hold that gives <paramref name="force"/> beyond it, at most 1.</summary>
    private static double ShareAgainstHold(double force, double hold, double thrust)
    {
        if (force >= hold + thrust) return 1;
        double sum = 2 * hold + thrust;
        return 2 * force / (sum + Math.Sqrt(Math.Max(0, sum * sum - 4 * hold * force)));
    }
}
