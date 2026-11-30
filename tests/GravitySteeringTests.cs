using System;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>Gravity steering, checked against the game's own way of adding the forces.</summary>
public static class GravitySteeringTests
{
    private const double OneG = ThrustRules.StandardGravity;

    /// <summary>[M10], 30 Nov: grid thrust in N, drills forward.</summary>
    private static readonly GravitySteering.Thrust M10 =
        new(new Vector3(120_000, 560_000, 120_000), new Vector3(120_000, 160_000, 120_000));

    private static readonly GravitySteering.Thrust NoDown =
        new(new Vector3(120_000, 560_000, 120_000), new Vector3(120_000, 0, 120_000));

    /// <summary>
    /// The game's forces on one axis for one input, beyond the full hold, as ComputeThrust adds them: the hold is cut
    /// by an input against it, and the input then samples the thrust left that way.
    /// </summary>
    private static double GameForce(double input, double hold, double positive, double negative)
    {
        double left = input * hold < 0 ? hold * (1 - Math.Abs(input)) : hold;
        double reach = input >= 0 ? positive - left : negative + left;
        return left + input * reach - hold;
    }

    public static void InNoGravityNothingChanges()
    {
        GravitySteering.Thrust steering = GravitySteering.Steering(M10, Vector3.Zero);
        Assert.Equal(M10, steering);
        Vector3 input = new(0.2f, -0.3f, 1);
        Assert.Equal(input, GravitySteering.GameInput(input, M10, Vector3.Zero));
    }

    public static void TheGameGivesTheForceThatWasAskedFor()
    {
        foreach (GravitySteering.Thrust raw in new[] { M10, NoDown })
            foreach (double tonnes in new[] { 12.6, 30, 45.7 })
            {
                float hold = (float)(tonnes * 1000 * OneG);
                Vector3 up = new(0, hold, 0);
                GravitySteering.Thrust steering = GravitySteering.Steering(raw, up);
                foreach (float even in new[] { -0.3f, -0.1f, -0.01f, 0.01f, 0.1f, 0.3f })
                {
                    float game = GravitySteering.GameInput(new Vector3(0, even, 0), raw, up).Y;
                    double asked = even * (even > 0 ? steering.Positive.Y : steering.Negative.Y);
                    double given = GameForce(game, hold, raw.Positive.Y, raw.Negative.Y);
                    Assert.True(Math.Abs(given - asked) < 1 + 0.001 * Math.Abs(asked),
                        $"{tonnes} t, input {even}: asked {asked:0}, given {given:0}");
                }
            }
    }

    public static void WithoutDownThrustersTheShipStillGoesDown()
    {
        Vector3 up = new(0, 448_000, 0);
        GravitySteering.Thrust steering = GravitySteering.Steering(NoDown, up);
        Assert.Near(448_000 * 1.7, steering.Negative.Y, "down");
        Assert.Near(112_000, steering.Positive.Y, "up: only what is left over");
        float game = GravitySteering.GameInput(new Vector3(0, -0.3f, 0), NoDown, up).Y;
        Assert.Near(-0.3, game, "the largest input stays the largest");
        Assert.True(ThrustMath.TryDrive(steering.Positive, steering.Negative, new Vector3(0, -20_000, 0),
            Vector3.Zero, out _), "can be driven down");
    }

    /// <summary>The check against the log of 30 Nov: input 0.0056 up added about 0.19 m/s2.</summary>
    public static void TheDepartureLogFits()
    {
        double hold = 12_566 * OneG;
        double added = GameForce(0.0056, hold, 560_000, 160_000) / 12_566;
        Assert.True(Math.Abs(added - 0.19) < 0.01, $"{added:0.000} m/s2");
    }

    public static void AnAxisAboveTheDampenerLimitStaysThere()
    {
        Vector3 up = new(0, 448_000, 0);
        float game = GravitySteering.GameInput(new Vector3(0, -0.0012f, 0), M10, up).Y;
        Assert.True(game <= -FlightLimits.MinInput, $"{game}");
    }

    public static void AHoldAlongTheShipUsesUpTheThrustThatWay()
    {
        // Nose down: the ship is held with its back thrusters (+Z here).
        Vector3 hold = new(0, 400_000, 90_000);
        GravitySteering.Thrust steering = GravitySteering.Steering(M10, hold);
        Assert.Near(30_000, steering.Positive.Z, "back: what is left");
        Assert.Near(120_000 + 1.7 * 90_000, steering.Negative.Z, "forward: letting go and pushing");
        // More than the thrusters can hold: very little left, not nothing.
        steering = GravitySteering.Steering(M10, new Vector3(0, 400_000, 213_000));
        Assert.Near(1_200, steering.Positive.Z, "floor");
    }

    public static void MayMissIsTheDownwardDirectionOnlyWithAir()
    {
        Vector3 gravity = new(0.2f, -9.7f, -1.2f);
        Assert.Equal((ShipDirection?)ShipDirection.Down, ThrustRules.MayMiss(gravity, 1));
        Assert.Equal((ShipDirection?)null, ThrustRules.MayMiss(gravity, 0), "a moon without air");
        Assert.Equal((ShipDirection?)null, ThrustRules.MayMiss(Vector3.Zero, 1), "space");
        ShipThrust thrust = new(120, 120, 120, 120, 560, 0);
        Assert.Equal((ShipDirection?)ShipDirection.Down, thrust.FirstMissingExcept(null));
        Assert.Equal((ShipDirection?)null, thrust.FirstMissingExcept(ShipDirection.Down));
        Assert.Near(120, thrust.WeakestExcept(ShipDirection.Down), "weakest");
        Assert.Equal(ShipDirection.Down, ThrustRules.SeenAlongDrills(ShipDirection.Down, new Vector3(0, 0, -1)));
        Assert.Equal(ShipDirection.Back, ThrustRules.SeenAlongDrills(ShipDirection.Forward, new Vector3(0, 0, 1)));
    }

    public static void TheSteepestAngleOfM10()
    {
        Assert.True(Math.Abs(SteepRule.MaxDegrees(120_000, 120_000, 45_682, OneG) - 12.37) < 0.05, "full");
        Assert.Near(90, SteepRule.MaxDegrees(120_000, 120_000, 5_000, OneG), "light: any angle");
        Assert.True(Math.Abs(SteepRule.SlopeDegrees(new Vector3(100, -17.633f, 0), new Vector3(0, -9.8f, 0)) - 10) < 0.01,
            "10 down");
        Assert.True(Math.Abs(SteepRule.SlopeDegrees(new Vector3(100, 17.633f, 0), new Vector3(0, -9.8f, 0)) - 10) < 0.01,
            "10 up");
    }
}
