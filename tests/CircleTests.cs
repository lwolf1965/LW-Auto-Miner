using System;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class CircleTests
{
    private static readonly Vector3 Nose = new(0, 0, 1); // Lone's miner: ship-backward

    private static Quaternion[] Poses() => new[]
    {
        Quaternion.Identity,
        Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 2.1f),
        new Quaternion(0.64405376f, 0.5809918f, 0.4968483f, 0.028018367f) // a logged drill start rotation
    };

    private static void Close(double expected, double actual, double tolerance, string what) =>
        Assert.True(Math.Abs(expected - actual) <= tolerance, $"{what} expected about <{expected}> but was <{actual}>");

    public static void RollAboutTheNoseKeepsTheNoseDirection()
    {
        foreach (Quaternion pose in Poses())
        {
            Quaternion rolled = Attitude.RollAboutNose(pose, Nose, 12);
            Vector3 before = Vector3.Transform(Nose, pose), after = Vector3.Transform(Nose, rolled);
            Close(0, (before - after).Length(), 1e-4, "nose direction change");
            Close(12, Attitude.Error(pose, rolled).Radians * 180 / Math.PI, 0.01, "roll angle");
        }
    }

    public static void NoseStaysAtTheConeAngleAllTheWayRound()
    {
        double cone = 10 * Math.PI / 180;
        foreach (Quaternion straight in Poses())
        {
            Vector3 line = Vector3.Transform(Nose, straight);
            for (int i = 0; i < 16; i++)
            {
                Quaternion wanted = CircleMath.Wanted(straight, Nose, cone, i * Math.PI / 8);
                Close(10, CircleMath.DegreesBetween(line, Vector3.Transform(Nose, wanted)), 0.05, "phase " + i);
            }
        }
    }

    public static void NoseGoesRoundTheLine()
    {
        foreach (Quaternion straight in Poses())
        {
            Vector3 line = Vector3.Transform(Nose, straight);
            Vector3 Tip(double phase)
            {
                Vector3 nose = Vector3.Transform(Nose, CircleMath.Wanted(straight, Nose, 0.17, phase));
                return Vector3.Normalize(nose - line * Vector3.Dot(nose, line));
            }
            Vector3 first = Tip(0);
            Close(90, CircleMath.DegreesBetween(first, Tip(Math.PI / 2)), 0.1, "a quarter round");
            Close(180, CircleMath.DegreesBetween(first, Tip(Math.PI)), 0.1, "half round");
        }
    }

    public static void NoConeIsStraight()
    {
        foreach (Quaternion straight in Poses())
            Assert.Near(0, Attitude.Error(straight, CircleMath.Wanted(straight, Nose, 0, 1.3)).Radians);
    }

    public static void TurningByTheAttitudeErrorFollowsTheCircle()
    {
        // The same steps as in the plugin, without the game: the largest angle reached and how far it lags.
        Quaternion straight = Poses()[2];
        Quaternion current = straight;
        Vector3 line = Vector3.Transform(Nose, straight);
        double most = 0, worstLag = 0;
        const double dt = 1.0 / 60;
        for (double t = 0.0; t < 2 * MiningScenario.CircleTurnSeconds; t += dt)
        {
            Quaternion wanted = CircleMath.Wanted(straight, Nose,
                CircleMath.Cone(t, MiningScenario.CircleDegrees * Math.PI / 180, MiningScenario.CircleOpenSeconds),
                2 * Math.PI * t / MiningScenario.CircleTurnSeconds);
            (Vector3 axis, double radians) = Attitude.Error(current, wanted);
            double rate = Math.Min(FlightLimits.TurnMaxRate, MiningScenario.CircleGain * radians);
            if (rate > 0)
                current = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, (float)(rate * dt)) * current);
            most = Math.Max(most, CircleMath.DegreesBetween(line, Vector3.Transform(Nose, current)));
            worstLag = Math.Max(worstLag, radians * 180 / Math.PI);
        }
        Assert.True(most > 9 && most < 10.6, "reaches the angle: " + most);
        Assert.True(worstLag < 3.5, "lags little: " + worstLag);
        Assert.True(MiningScenario.CircleMaxTurned > most + 5, "far from the stop limit");
    }

    public static void ConeOpensEvenly()
    {
        Assert.Near(0, CircleMath.Cone(0, 1, 3));
        Assert.Near(0.5, CircleMath.Cone(1.5, 1, 3));
        Assert.Near(1, CircleMath.Cone(60, 1, 3));
    }

    public static void CreepsForwardAndBackToTheLine()
    {
        Vector3 line = new(0, 0, 1);
        Vector3 a = CircleMath.Acceleration(line, Vector3.Zero, Vector3.Zero, 0.15, 0.2, 0.5);
        Assert.Near(0.3, a.Z);
        a = CircleMath.Acceleration(line, new Vector3(0.1f, 0, 0), line * 0.15f, 0.15, 0.2, 0.5);
        Assert.Near(-0.2, a.X);
        Assert.Near(0, a.Z);
        a = CircleMath.Acceleration(line, new Vector3(5, 0, 0), Vector3.Zero, 0.15, 0.2, 0.5);
        Assert.Near(0.5, a.Length(), "limited");
    }

    public static void ADrillPushesForwardAfterEveryQuarterTurn()
    {
        Assert.Near(0.15, CircleMath.ForwardSpeed(1, 0.15, 2, 12, 1), "cone still opening");
        Assert.Near(0.15, CircleMath.ForwardSpeed(2.9, 0.15, 2, 12, 1), "before the first quarter");
        Assert.Near(0.30, CircleMath.ForwardSpeed(3.5, 0.15, 2, 12, 1), "just after 90 degrees");
        Assert.Near(0.15, CircleMath.ForwardSpeed(4.5, 0.15, 2, 12, 1), "push over");
        Assert.Near(0.30, CircleMath.ForwardSpeed(6.2, 0.15, 2, 12, 1), "after 180 degrees");
        Assert.Near(0.30, CircleMath.ForwardSpeed(12.5, 0.15, 2, 12, 1), "after a full turn");
    }

    public static void EachStallAtOneSpotBacksOffFurther()
    {
        Assert.Equal(2.0, MiningScenario.BackOff(1), "first stall");
        Assert.Equal(6.0, MiningScenario.BackOff(2), "second");
        Assert.Equal(10.0, MiningScenario.BackOff(3), "third");
        Assert.Equal(14.0, MiningScenario.BackOff(4), "fourth");
        Assert.Equal(14.0, MiningScenario.BackOff(9), "capped");
    }

    public static void CircleAndRemoveTakeTurnsThenBack()
    {
        EscapePolicy policy = new(MiningScenario.SameSpot, MiningScenario.EscapeOrder);
        int[] turns = { 0, 1, 2, 3, 4, 5 };
        foreach (int expected in turns) Assert.Equal(expected, policy.Next(18.3 + expected * 0.1), $"stall {expected + 1} at one spot");
        Assert.Equal(EscapePolicy.GoBack, policy.Next(18.5));
        Assert.Equal(0, policy.Next(23.2), "new spot: circle first again");
    }
}
