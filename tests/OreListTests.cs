using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using ClientPlugin.Ui;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>The ore markers a miner can pick: listed once each, and which line the dropdown selects.</summary>
public static class OreListTests
{
    private static OrePoint At(string ore, double x, string source = "miner detector") => new(
        new OreTarget(new OreName(ore, ore.Replace("Ore", "")), new Vector3D(x, 0, 0), new Vector3D(43, 42, 40), source),
        Math.Abs(x));

    private static double[] Places(IEnumerable<OrePoint> points) =>
        points.Select(p => (double)p.Target.Position.X).ToArray();

    public static void MarkersAreGroupedByOreTheNearestFirst()
    {
        List<OrePoint> list = OrePoints.List(new[] { At("IronOre", 90), At("CopperOre", 200), At("IronOre", 30) });
        Assert.True(Places(list).SequenceEqual(new[] { 200.0, 30, 90 }), string.Join(" ", Places(list)));
    }

    public static void ADepositTwoDetectorsSeeIsListedOnce()
    {
        List<OrePoint> list = OrePoints.List(new[]
            { At("IronOre", 30), At("IronOre", 34, "mother detector"), At("IronOre", 60, "mother detector") });
        Assert.True(Places(list).SequenceEqual(new[] { 30.0, 60 }), "the first one given stays");
    }

    public static void CloseMarkersOfOneDetectorOrOfTwoOresStay()
    {
        Assert.Equal(2, OrePoints.List(new[] { At("IronOre", 30), At("IronOre", 33) }).Count, "one detector");
        Assert.Equal(2, OrePoints.List(new[] { At("IronOre", 30), At("IceOre", 31, "mother detector") }).Count, "two ores");
    }

    public static void TheClosestMarkerIsOfTheSameOreAndWithinReach()
    {
        OrePoint[] points = { At("IronOre", 30), At("IronOre", 80), At("IceOre", 70) };
        Assert.Equal(points[1], OrePoints.Closest(points, "IronOre", new Vector3D(71, 0, 0)), "same ore");
        Assert.True(OrePoints.Closest(points, "IronOre", new Vector3D(55, 0, 0), OrePoints.PickReach) == null, "gone");
        Assert.True(OrePoints.Closest(points, "GoldOre", Vector3D.Zero) == null, "no such ore");
    }

    public static void APointIsUsedWhenItIsTheSameOrItsBoxOverlaps()
    {
        // Boxes 43 m wide along x: they touch when the markers are 43 m apart.
        OrePoint[] points = { At("IronOre", 0), At("IceOre", 42), At("IronOre", 44) };
        List<OrePoint> marked = OrePoints.MarkUsed(points, new[] { ("Miner [M2]", At("IronOre", 0).Target) });
        Assert.True(marked.Select(p => p.UsedBy).SequenceEqual(new[] { "Miner [M2]", "Miner [M2]", null }),
            string.Join("|", marked.Select(p => p.UsedBy)));
        Assert.True(OrePoints.MarkUsed(points, Array.Empty<(string, OreTarget)>()).All(p => p.UsedBy == null), "no flight");
    }

    public static void ATripThatCrossesTheRoomOfAWorkingMinerIsUsed()
    {
        // M2 flies from the origin along x to its deposit box at x = 100, y = 0.
        Claim m2 = new("M2", "Miner [M2]", 5, new[] { Vector3D.Zero, new Vector3D(100, 0, 0) },
            new WorldBox(new Vector3D(100, 0, 0), new Vector3D(43, 42, 40)));
        OrePoint far = At("IronOre", 0) with { Target = At("IronOre", 0).Target with { Position = new Vector3D(100, 100, 0) } };
        OrePoint across = At("IronOre", 0) with { Target = At("IronOre", 0).Target with { Position = new Vector3D(60, -100, 0) } };
        // The miner starts at y = 200: the trip to "across" passes through M2's line at x = 40, the other one stays clear.
        List<OrePoint> marked = OrePoints.MarkClashing(new[] { far, across }, new Vector3D(0, 200, 0), 5, new[] { m2 });
        Assert.True(marked[0].UsedBy == null, "clear trip");
        Assert.Equal("Miner [M2]", marked[1].UsedBy);
        Assert.True(OrePoints.MarkClashing(new[] { across }, new Vector3D(0, 200, 0), 5, Array.Empty<Claim>())[0].UsedBy == null, "nobody works");
        OrePoint used = across with { UsedBy = "Miner [M3]" };
        Assert.Equal("Miner [M3]", OrePoints.MarkClashing(new[] { used }, new Vector3D(0, 200, 0), 5, new[] { m2 })[0].UsedBy);
    }

    public static void TheDropdownDoesNotPreselectAUsedPoint()
    {
        OrePoint[] points = { At("IronOre", 0) with { UsedBy = "Miner [M2]" }, At("IronOre", 100) };
        (IReadOnlyList<OreItem> items, int index) = OreChoice.For(points, null, null);
        Assert.Equal(1, index, "the first free one");
        Assert.True(items[0].Used && !items[1].Used && !items[0].Text.Contains("Miner"), items[0].Text);
        Assert.Equal(0, OreChoice.For(points, null, points[0].Target).Index, "the player's pick stays");
    }

    public static void TheDropdownSelectsTheMinedMarkerThenTheLastPickThenTheFirst()
    {
        OrePoint[] detected = { At("CobaltOre", 10), At("CopperOre", 20), At("CopperOre", 120), At("IceOre", 5) };
        Assert.Equal(0, OreChoice.For(detected, null, null).Index, "first");
        Assert.Equal(2, OreChoice.For(detected, null, At("CopperOre", 119).Target).Index, "picked, a little moved");
        Assert.Equal(3, OreChoice.For(detected, At("IceOre", 6), detected[1].Target).Index, "mined wins");
        Assert.Equal(0, OreChoice.For(detected, null, At("GoldOre", 20).Target).Index, "picked ore not detected");
        (IReadOnlyList<OreItem> items, int index) = OreChoice.For(detected, At("IceOre", 50), null);
        Assert.Equal(5, items.Count, "the mined marker is not detected any more: its own line");
        Assert.Equal(4, index, "and it is selected");
        (IReadOnlyList<OreItem> empty, int none) = OreChoice.For(Array.Empty<OrePoint>(), null, detected[0].Target);
        Assert.Equal(OreChoice.None, empty[none], "nothing detected");
    }
}
