using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class LineOreTests
{
    private static readonly Vector3 Line = new(0, 0, -1);
    private const double Cone = 10 * Math.PI / 180;

    /// <summary>A cut 1.5 m to the side and 3.265 m ahead, as one of the two drills in the test ship.</summary>
    private static (Vector3 Across, double Along)[] Places() =>
        CollectSweep.Places(new Vector3(1.5f, 0, -3.265f), Quaternion.Identity, Line, Line, Cone).ToArray();

    public static void TheCircleCarriesACutRoundItsPlace()
    {
        (Vector3 Across, double Along)[] places = Places();
        Assert.True(places.Length > 8, "the straight place and the circle");
        Assert.True(Math.Abs(places[0].Across.X - 1.5) < 0.01 && Math.Abs(places[0].Along - 3.265) < 0.01, "straight place");
        // 10 degrees move a point 3.265 m ahead by about 0.57 m.
        float farthest = places.Max(p => (p.Across - places[0].Across).Length());
        Assert.True(farthest is > 0.5f and < 0.65f, $"moved by {farthest}");
    }

    public static void OreIsReachedOnlyNearAPlaceAndBetweenTheEnds()
    {
        List<Vector3D> across = Places().Select(p => (Vector3D)p.Across).ToList();
        Vector3D start = new(0, 0, 0);
        Vector3D unit = (Vector3D)Line;
        double? At(double x, double y, double ahead) =>
            CollectSweep.Along(new Vector3D(x, y, -ahead), start, unit, across, 2.6, 3, 40);

        Assert.True(At(0, 0, 10) is { } along && Math.Abs(along - 10) < 0.01, "on the line");
        Assert.True(At(4.4, 0, 10) != null, "at the side, only the circle reaches it");
        Assert.True(At(5, 0, 10) == null, "too far to the side");
        Assert.True(At(0, 4, 10) == null, "too far up");
        Assert.True(At(0, 0, 2) == null, "behind the cuts");
        Assert.True(At(0, 0, 41) == null, "past the end");
    }

    public static void TheLineEndsOnlyAfterEnoughEmptyLooksInARow()
    {
        LineOreRule rule = new();
        Assert.True(!rule.Over(true, false), "first empty look");
        Assert.True(!rule.Over(true, true), "ore again");
        Assert.True(!rule.Over(true, false), "counted from the start again");
        Assert.True(rule.Over(true, false), "second empty look in a row");
    }

    public static void NoAsteroidDataCountsAsOre()
    {
        LineOreRule rule = new();
        rule.Over(true, false);
        for (int i = 0; i < 5; i++) Assert.True(!rule.Over(false, false), "unknown");
        Assert.True(!rule.Over(true, false), "the count starts again");
    }

    public static void ALookIsDueOnceInEachInterval()
    {
        LineOreRule rule = new();
        int due = 0;
        for (int i = 0; i < 600; i++)
            if (rule.Due(1.0 / 60)) due++;
        Assert.True(due is 9 or 10, $"{due} looks in 10 s");
    }
}
