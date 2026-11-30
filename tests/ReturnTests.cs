using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;
using System.Collections.Generic;

namespace LwAutoMiner.Tests;

public static class ReturnTests
{
    public static void FastOnlyWhenOnTheLineAndStraight()
    {
        Assert.True(ReturnRules.Aligned(0.05, 0.22), "after a turn straight");
        Assert.False(ReturnRules.Aligned(0.25, 0.22), "off the line");
        Assert.False(ReturnRules.Aligned(0.05, 0.8), "turned");
        Assert.False(ReturnRules.Aligned(0.1, 2.47), "the turn the ship came out with on 27 Nov");
    }

    public static void TheDrillLineMovesOnlyByWhatTheShipMoved()
    {
        Vector3 shift = ReturnRules.Shifted(new Vector3(0.3f, 0, 0), new Vector3(0.008f, 0, 0), 1);
        Assert.Near(0.308, shift.Length(), "a move of 8 mm");
    }

    public static void AllMovesOfTheDrillLineTogetherStayInsideTheLimit()
    {
        Vector3 shift = ReturnRules.Shifted(new Vector3(0.9f, 0, 0), new Vector3(0, 0.9f, 0), 1);
        Assert.Near(1, shift.Length(), "cut to the limit");
    }

    public static void TheOuterRaysOfAScanSitOnTheEdges()
    {
        IReadOnlyList<float> places = ScanRules.Places(5);
        Assert.Equal(5, places.Count, "five");
        Assert.Near(-1, places[0], "one edge");
        Assert.Near(0, places[2], "middle");
        Assert.Near(1, places[4], "other edge");
        Assert.Equal(11, ScanRules.CountFor(5, 0.5), "5 m wide");
        Assert.Equal(7, ScanRules.CountFor(3, 0.5), "3 m high");
    }

    public static void ARowOfRaysReadsAsAColumnPerRay() =>
        Assert.Equal("  0.25     . -1.50", ScanRules.Row(new double?[] { 0.25, null, -1.5 }), "row");
}
