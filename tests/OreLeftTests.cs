using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class OreLeftTests
{
    public static void CellsFallIntoBandsByDistanceAndDepth()
    {
        var tally = new OreLeftTally();
        tally.Add(-2, 0, 2, 60);   // behind, 2 m up
        tally.Add(5, 5, 0, 60);    // first third, 5 m right
        tally.Add(30, 0, -8, 60);  // middle, 8 m down
        tally.Add(60, -15, 0, 60); // last third, 15 m left
        tally.Add(61, 18, 24, 60); // beyond, 30 m
        Assert.Equal(5, tally.Cells, "cells");
        Assert.Equal("1,1,1,1,1", string.Join(",", tally.ByAcross), "distance bands");
        Assert.Equal("1,1,1,1,1", string.Join(",", tally.ByDepth), "depth parts");
        Assert.Equal("2,1,1,1", string.Join(",", tally.BySide), "sides");
        Assert.Near(2, tally.Nearest, "nearest");
        Assert.Near(30, tally.Farthest, "farthest");
    }

    public static void AnEmptyTallyCanBeDescribed()
    {
        Assert.True(new OreLeftTally().Describe().Contains("cells=0"), "empty");
    }
}
