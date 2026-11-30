using System;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>Moves across two ship axes: thrust, side axes, and the room the ship box needs.</summary>
public static class MoveTests
{
    // Thrust towards +axes and -axes, newtons: sideways weaker than up and down.
    private static readonly Vector3 Positive = new(100, 300, 500);
    private static readonly Vector3 Negative = new(100, 200, 500);

    private static void Same(Vector3 expected, Vector3 got, string what) =>
        Assert.True((expected - got).Length() < 0.0001f, $"{what}: expected {expected}, got {got}");

    public static void AlongAGridAxisThrustAndInputAreAsBefore()
    {
        Vector3 down = new(0, -1, 0);
        Assert.Near(200, ThrustMath.Along(Positive, Negative, down), "that way");
        Assert.Near(300, ThrustMath.Along(Positive, Negative, -down), "back");
        Same(down * 0.2f, ThrustMath.Input(Positive, Negative, down, 0.2f), "forwards");
        Same(down * -0.2f, ThrustMath.Input(Positive, Negative, down, -0.2f), "braking");
    }

    public static void OnASlantedAxisTheForceStaysOnTheAxis()
    {
        Vector3 axis = Vector3.Normalize(new Vector3(6.9f, -4.68f, 0));
        foreach (float share in new[] { 0.3f, -0.3f, 1f })
        {
            Vector3 input = ThrustMath.Input(Positive, Negative, axis, share);
            Vector3 force = new(input.X * (input.X >= 0 ? Positive.X : Negative.X),
                input.Y * (input.Y >= 0 ? Positive.Y : Negative.Y), 0);
            double along = ThrustMath.Along(Positive, Negative, share >= 0 ? axis : -axis);
            Same(axis * (float)(share * along), force, $"share {share}");
            Assert.True(Math.Abs(input.X) <= Math.Abs(share) + 1e-5 && Math.Abs(input.Y) <= Math.Abs(share) + 1e-5,
                "no input above the share");
        }
        Assert.Near(100 / axis.X, ThrustMath.Along(Positive, Negative, axis), "the weak side thrust sets it");
    }

    public static void ASlantedAxisWithoutThrustOnOnePartHasNone()
    {
        Assert.Near(0, ThrustMath.Along(new Vector3(0, 300, 500), Negative, Vector3.Normalize(new Vector3(1, 1, 0))));
    }

    public static void TheSideAxesOfASlantedAxisAreAcrossIt()
    {
        foreach (Vector3 raw in new[] { new Vector3(1, -1, 0), new Vector3(0, 3, 4), new Vector3(2, 1, 1) })
        {
            Vector3 axis = Vector3.Normalize(raw);
            (Vector3 a, Vector3 b) = ShipAxes.SideAxes(axis);
            Assert.Near(0, Vector3.Dot(a, axis), "a across");
            Assert.Near(0, Vector3.Dot(b, axis), "b across");
            Assert.Near(0, Vector3.Dot(a, b), "across each other");
            Assert.Near(1, a.Length(), "a unit");
            Assert.Near(1, b.Length(), "b unit");
        }
        Assert.True(ShipAxes.SideAxes(new Vector3(0, 0, 1)) == (new Vector3(1, 0, 0), new Vector3(0, 1, 0)), "as before");
    }

    public static void AMoveAxisCloseToAGridAxisIsThatAxis()
    {
        Assert.True(ShipAxes.MoveAxis(new Vector3(0.1f, 0.05f, -6.9f)) == new Vector3(0, 0, -1), "small parts dropped");
        Vector3 corner = ShipAxes.MoveAxis(new Vector3(0.02f, -4.68f, 6.9f));
        Assert.Near(0, corner.X, "the small one dropped");
        Assert.Near(1, corner.Length(), "unit");
        Assert.False(ShipAxes.IsGridAxis(corner), "slanted");
        Assert.Equal("down+backward", ShipAxes.NameOf(corner), "name");
    }

    public static void ABoxReachesWhatLiesInItsWayAndNothingBesideIt()
    {
        SweptBox box = new(new Vector3D(1, 1, 1), new Vector3D(10, 0, 0));
        Assert.Equal<double?>(0, box.FirstReach(new Vector3D(0.5, 0, 0)), "inside at the start");
        Assert.Near(0.4, box.FirstReach(new Vector3D(5, 0.9, -0.9)) ?? -1, "in the way");
        Assert.Equal<double?>(null, box.FirstReach(new Vector3D(5, 1.1, 0)), "beside");
        Assert.Equal<double?>(null, box.FirstReach(new Vector3D(11.5, 0, 0)), "past the end");
        Assert.Equal<double?>(null, box.FirstReach(new Vector3D(-1.5, 0, 0)), "behind");
        Assert.True(box.FirstReach(new Vector3D(10.9, 0, 0)) != null, "the front at the end");
    }

    public static void ASlantedBoxMoveLeavesTheCornersOfItsOutlineFree()
    {
        SweptBox box = new(new Vector3D(1, 1, 1), new Vector3D(10, 10, 0));
        Assert.True(box.FirstReach(new Vector3D(5, 5, 0)) != null, "on the way");
        Assert.True(box.FirstReach(new Vector3D(5, 6.9, 0)) != null, "within a box of the way");
        Assert.Equal<double?>(null, box.FirstReach(new Vector3D(10, 0, 0)), "one corner");
        Assert.Equal<double?>(null, box.FirstReach(new Vector3D(0, 10, 0)), "the other");
    }
}
