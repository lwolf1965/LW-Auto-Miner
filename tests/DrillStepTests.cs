using System;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class DrillStepTests
{
    public static void LonesDrillNumbers()
    {
        Assert.Equal(1.0, MiningScenario.DrillSpeedCap, "drilling speed");
        Assert.Equal(0.5, MiningScenario.BackOutSpeedCap, "unchanged");
        Assert.Equal(2.0, MiningScenario.OreLookAhead, "ore check ahead of the remove cut");
        Assert.Equal(MiningScenario.CircleTurnSeconds, MiningScenario.CircleClearSeconds, "back to remove after a turn without ore");
        Assert.Equal(2.0, MiningScenario.BackOffDistance, "back off");
        Assert.Equal(3.0, MiningScenario.PastStuck, "escape past the stuck spot");
        Assert.Equal(10.0, MiningScenario.CircleDegrees, "nose circle");
        Assert.Equal(1, MiningScenario.CircleTries, "circle once per spot");
        Assert.Equal(3, MiningScenario.BackOffTries, "tries at one spot");
        Assert.Equal(1.0, MiningScenario.SameSpot, "same spot");
        Assert.Equal(3.0, FlightLimits.NoProgressSeconds, "no progress");
    }

    public static void PlanEndsWithTheCollectCutAtTheFarSide()
    {
        Assert.True(DrillPlan.TryMake(54, 71, 5, out DrillPlan plan));
        Assert.Near(66, plan.Length, "far side minus collect reach");
        Assert.True(DrillPlan.TryMake(-4, 9, 5, out plan), "already inside the box");
        Assert.Near(4, plan.Length, "to the far side");
        Assert.False(DrillPlan.TryMake(-20, 3, 5, out _), "far side already reached");
    }

    public static void StuckTexts()
    {
        Assert.Equal("Stopped: stuck in ore 52/66 m", FlightText.Stopped(StopReason.Stuck, FlightText.Stuck(true, 52.2, 66)));
        Assert.Equal("Stopped: stuck in rock 8/66 m", FlightText.Stopped(StopReason.Stuck, FlightText.Stuck(false, 8.4, 66)));
        Assert.Equal("Stopped: back out blocked", FlightText.Stopped(StopReason.BackOutBlocked));
    }

    public static void LineThroughABox()
    {
        Vector3D size = new(10, 20, 30);
        Assert.True(DrillPlan.TryCrossBox(Vector3D.Zero, new Vector3D(1, 0, 0), new Vector3D(50, 0, 0),
            size, out double near, out double far));
        Assert.Near(45, near, "near");
        Assert.Near(55, far, "far");
        Assert.True(DrillPlan.TryCrossBox(Vector3D.Zero, new Vector3D(-1, 0, 0), new Vector3D(-50, 2, 3), size, out near, out far));
        Assert.Near(45, near, "other way");
        Vector3D slant = new(0.6, 0.8, 0);
        Assert.True(DrillPlan.TryCrossBox(Vector3D.Zero, slant, slant * 60, size, out near, out far));
        Assert.Near(60 - 5 / 0.6, near, "slanted near: x side first");
        Assert.Near(60 + 5 / 0.6, far, "slanted far");
        Assert.False(DrillPlan.TryCrossBox(Vector3D.Zero, new Vector3D(1, 0, 0), new Vector3D(50, 30, 0), size, out _, out _), "miss");
        Assert.False(DrillPlan.TryCrossBox(Vector3D.Zero, new Vector3D(1, 0, 0), new Vector3D(-50, 0, 0), size, out _, out _), "behind");
        Assert.True(DrillPlan.TryCrossBox(Vector3D.Zero, new Vector3D(1, 0, 0), new Vector3D(2, 0, 0), size, out near, out far), "inside");
        Assert.True(near < 0 && far > 0, "inside the box");
    }

    /// <summary>Checks that applying the turn gets the ship closer. Roll is part of it.</summary>
    public static void AlignTurnGoesTheRightWayWithRoll()
    {
        Quaternion wanted = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 0.7f);
        foreach (Vector3 axis in new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1) })
        {
            Quaternion off = Quaternion.CreateFromAxisAngle(axis, 0.05f);
            // Built from vectors, so that no rule about the order of quaternion products is needed.
            Quaternion current = Turned(wanted, off);
            (Vector3 turn, double radians) = Attitude.Error(current, wanted);
            Assert.True(Math.Abs(radians - 0.05) < 0.001, $"angle {radians}");
            Quaternion after = Turned(current, Quaternion.CreateFromAxisAngle(turn, (float)radians));
            Assert.True(Attitude.Error(after, wanted).Radians < 0.001, "closed");
        }
        Assert.True(Attitude.Error(wanted, wanted).Radians < 0.001, "already there");
    }

    /// <summary>The orientation after turning <paramref name="start"/> by a turn given in world axes.</summary>
    private static Quaternion Turned(Quaternion start, Quaternion turn)
    {
        Quaternion a = start * turn;
        Quaternion b = turn * start;
        Vector3 wanted = Vector3.Transform(Vector3.Transform(new Vector3(0.3f, 0.5f, 0.8f), start), turn);
        return Vector3.Distance(Vector3.Transform(new Vector3(0.3f, 0.5f, 0.8f), a), wanted) < 0.001f ? a : b;
    }

    public static void DrillTextsAreMeasuredFromTheStopPoint()
    {
        Assert.Equal("Drilling 3/15 m", FlightText.Drilling(3.2, 15));
        Assert.Equal("Backing out 8/15 m", FlightText.BackingOut(8.1, 15));
        Assert.Equal("Backing out 0/15 m", FlightText.BackingOut(-0.1, 15));
        Assert.Equal("Braking", FlightText.Braking);
    }

    public static void RockSetsThePaceNotTheCalculatedTimeLimit()
    {
        Assert.Equal(MiningScenario.DrillTimeLimit, FlightLimits.TimeLimit(MiningScenario.Drilling(64), 0.25));
        Assert.Equal(460.0, FlightLimits.TimeLimit(MiningScenario.Drilling(200), 0.25), "long way in");
        Assert.Equal(MiningScenario.DrillTimeLimit, FlightLimits.TimeLimit(MiningScenario.BackOut(60), 0.25));
        Assert.Equal(460.0, FlightLimits.TimeLimit(MiningScenario.BackOut(100), 0.25), "long way back");
        Assert.True(FlightLimits.TimeLimit(MiningScenario.Departure, 0.25) < 60, "other legs keep the formula");
    }

    public static void NoProgressAfterThreeSecondsAtAStand()
    {
        ProgressWatch watch = new(0.1, 3);
        for (int i = 0; i < 29; i++) Assert.False(watch.Stalled(0.05, 0.1), "step " + i);
        Assert.False(watch.Stalled(0.05, 0.05));
        Assert.True(watch.Stalled(0.05, 0.1), "over 3 s");
        Assert.Equal(0.05, watch.Furthest);
    }

    public static void SlowButSteadyIsProgress()
    {
        ProgressWatch watch = new(0.1, 3);
        for (int i = 1; i <= 600; i++) Assert.False(watch.Stalled(i * 0.005, 0.1), "0.05 m/s, step " + i);
    }

    public static void MovingBackAndForthIsNotProgress()
    {
        ProgressWatch watch = new(0.1, 3);
        watch.Stalled(1.0, 0.1);
        bool stalled = false;
        for (int i = 0; i < 31; i++) stalled |= watch.Stalled(i % 2 == 0 ? 0.8 : 1.05, 0.1);
        Assert.True(stalled);
        Assert.Equal(1.05, watch.Furthest);
    }

    public static void CargoIsFullAtTheMaximum()
    {
        Assert.False(new CargoLoad(798_500, 800_000).Full);
        Assert.True(new CargoLoad(799_400, 800_000).Full, "counted in whole tonnes");
        Assert.True(new CargoLoad(800_000, 800_000).Full);
        Assert.False(new CargoLoad(800_000, null).Full, "unknown maximum does not stop the drills");
    }
}
