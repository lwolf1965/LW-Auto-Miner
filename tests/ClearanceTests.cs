using System.Collections.Generic;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;
using System.Linq;

namespace LwAutoMiner.Tests;

public static class ClearanceTests
{
    private static readonly Vector3 Right = new(1, 0, 0), Up = new(0, 1, 0), Back = new(0, 0, 1);

    private static List<SideRoom> Room(double? right, double? left, double? up, double? down) => new()
    {
        new(Right, "right", right, null), new(-Right, "left", left, null),
        new(Up, "up", up, null), new(-Up, "down", down, null)
    };

    public static void ATightTopWithRoomBelowMovesTheShipDownByHalfTheDifference()
    {
        CentreMove? move = ClearanceRules.Centre(Room(right: 1.5, left: 1.5, up: 0.05, down: 0.65));
        Assert.Equal(-Up, move.Value.Axis, "down");
        Assert.Near(0.3, move.Value.Metres, "half");
    }

    public static void OneMoveIsAtMostHalfAMetreAndNothingHitCountsAsTheRayRange()
    {
        CentreMove? move = ClearanceRules.Centre(Room(right: -0.2, left: null, up: 1, down: 1));
        Assert.Equal(-Right, move.Value.Axis, "left");
        Assert.Near(MiningScenario.CentreMaxShift, move.Value.Metres, "capped");
    }

    public static void NoMoveWhenNothingIsTightOrBothSidesAre()
    {
        Assert.True(ClearanceRules.Centre(Room(0.8, 2, 0.5, 1.4)) == null, "nothing tight");
        Assert.True(ClearanceRules.Centre(Room(0.1, 0.2, 0, 0.25)) == null, "tight on both sides");
        Assert.True(ClearanceRules.Centre(Room(null, null, null, null)) == null, "open space");
    }

    public static void OfTwoTightSidesTheMoreUnevenPairWins()
    {
        CentreMove? move = ClearanceRules.Centre(Room(right: 0.1, left: 0.6, up: 0.0, down: 0.9));
        Assert.Equal(-Up, move.Value.Axis, "the top pair differs more");
    }

    public static void TheWiggleStartsDownThenUpLeftRight()
    {
        IReadOnlyList<Vector3> pushes = ClearanceRules.WigglePushes(Back);
        Assert.Equal("down up left right",
            string.Join(" ", Enumerable.Select(pushes, p => ShipAxes.NearestAxis(p).Name)));
        foreach (Vector3 push in ClearanceRules.WigglePushes(Up)) Assert.Near(0, Vector3.Dot(push, Up), "across the nose");
    }

    public static void GettingFreeGoesThroughFiveWaysAndAMetreBackStartsAgain()
    {
        EscapePolicy ways = new(MiningScenario.SameSpot, 1, 1, 1, 1, 1);
        // The policy counts depth backwards, as BackWay gives it.
        for (int i = 0; i < 5; i++) Assert.Equal(i, ways.Next(-73.0 + i * 0.1), "next way");
        Assert.Equal(EscapePolicy.GoBack, ways.Next(-72.6), "all used");
        Assert.Equal(0, ways.Next(-71.5), "over 1 m further back");
        Assert.Equal(1, ways.Next(-71.8), "deeper again is the same spot");
    }
}
