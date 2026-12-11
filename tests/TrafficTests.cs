using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>When one miner has to wait for another, and when waiting would never end.</summary>
public static class TrafficTests
{
    private static Vector3D P(double x, double y = 0, double z = 0) => new(x, y, z);

    private static Claim Line(string tag, Vector3D from, Vector3D to, WorldBox? work = null) =>
        new(tag, "Miner " + tag, 8, new[] { from, to }, work);

    private static Claim Stands(string tag, Vector3D at) => new(tag, "Miner " + tag, 8, new[] { at });

    public static void AMinerAtWorkHoldsOnlyTheRockAroundIt()
    {
        // 4 Dec: M5 digging in a 199 m ice box made M1 wait with its way home 700 m from the tunnel.
        WorldBox ice = new(P(0), P(199, 152, 168));
        WorldBox? near = TrafficRules.Near(ice, P(0, 0, 0), TrafficRules.WorkReach);
        Assert.Near(80, near.Value.Size.X, "40 m each way");
        Assert.Near(80, near.Value.Size.Z);
        Claim busy = new("[M5]", "Miner M5", 8, new[] { P(0) }, near);
        Claim home = Line("[M1]", P(-300, 90), P(300, 90));
        Assert.Equal(0, TrafficRules.Blockers(home, new[] { busy }).Count, "a way 90 m beside the tunnel");
        Assert.Equal(1, TrafficRules.Blockers(Line("[M1]", P(-300, 30), P(300, 30)), new[] { busy }).Count, "through the work area");
        Assert.True(TrafficRules.Near(ice, P(500, 0, 0), 40) == null, "far from the box");
        // At the edge of the box only the part inside it is held.
        Assert.Near(44, TrafficRules.Near(ice, P(0, 0, 80), 40).Value.Size.Z, "cut by the box");
    }

    public static void SegmentsThatCrossOrPassEachOther()
    {
        Assert.Near(0, TrafficRules.SegmentDistance(P(-10), P(10), P(0, -10), P(0, 10)), "crossing");
        Assert.Near(5, TrafficRules.SegmentDistance(P(-10), P(10), P(0, -10, 5), P(0, 10, 5)), "one above the other");
        Assert.Near(3, TrafficRules.SegmentDistance(P(0), P(10), P(4, 3), P(20, 3)), "parallel");
        Assert.Near(5, TrafficRules.SegmentDistance(P(0), P(10), P(13, 4), P(30, 4)), "end to end");
        Assert.Near(7, TrafficRules.SegmentDistance(P(0), P(10), P(5, 7), P(5, 7)), "a point");
    }

    public static void BoxesThatTouchHaveNoDistance()
    {
        WorldBox box = new(P(0), P(10, 10, 10));
        Assert.Near(0, TrafficRules.BoxDistance(box, new WorldBox(P(8), P(8, 8, 8))), "overlap");
        Assert.Near(5, TrafficRules.BoxDistance(box, new WorldBox(P(18, 0, 0), P(16, 10, 10))), "side by side");
    }

    public static void AWayIsBlockedByALineAShipOrABoxCloseToIt()
    {
        Claim wanted = Line("[M1]", P(0), P(100));
        Assert.Equal(0, TrafficRules.Blockers(wanted, new[] { Line("[M2]", P(0, 19), P(100, 19)) }).Count, "19 m, needs 18");
        Blocker blocker = TrafficRules.Blockers(wanted, new[] { Line("[M2]", P(50, -40), P(50, 40)) }).Single();
        Assert.Equal("[M2]", blocker.Tag, "crossing lines");
        Assert.Near(18, blocker.Needed, "two radii and the margin");
        Assert.Equal(1, TrafficRules.Blockers(wanted, new[] { Stands("[M2]", P(60, 10)) }).Count, "a ship beside the line");
        WorldBox theirs = new(P(50, 35), P(40, 40, 40));
        Assert.Equal(1, TrafficRules.Blockers(wanted, new[] { Line("[M2]", P(50, 80), P(50, 35), theirs) }).Count,
            "15 m from the box it works in");
    }

    public static void AnOwnDepositBoxCounts()
    {
        Claim wanted = Line("[M1]", P(0), P(100), new WorldBox(P(100), P(40, 40, 40)));
        Assert.Equal(1, TrafficRules.Blockers(wanted, new[] { Stands("[M2]", P(100, 30)) }).Count, "10 m from my box");
        Assert.Equal(0, TrafficRules.Blockers(wanted, new[] { Stands("[M2]", P(100, 45)) }).Count, "25 m from it");
    }

    public static void ABlockerWithTheSameTagIsToldApartByItsKey()
    {
        Claim other = Stands("[M4]", P(50, 2)) with { Key = "[M4]#7" };
        Blocker blocker = TrafficRules.Blockers(Line("[M4]", P(0), P(100)) with { Key = "[M4]#3" }, new[] { other }).Single();
        Assert.Equal("[M4]#7", blocker.Key);
        Assert.Equal("[M4]", blocker.Tag);
    }

    public static void TheNearestBlockerComesFirst()
    {
        List<Blocker> blockers = TrafficRules.Blockers(Line("[M1]", P(0), P(100)),
            new[] { Stands("[M2]", P(20, 15)), Stands("[M3]", P(80, 2)) });
        Assert.Equal("[M3] [M2]", string.Join(" ", blockers.Select(b => b.Tag)));
    }

    public static void AMinerOnItsWayHomeGoesBeforeOneThatLeavesItsDock()
    {
        Claim home = Line("[M5]", P(0), P(100)) with { Remaining = 300 };
        Claim leaving = Line("[M2]", P(50, -40), P(50, 40)) with { Yielding = true };
        Assert.Equal(0, TrafficRules.Blockers(home, new[] { leaving }).Count, "the returning miner does not wait for it");
        Claim wantsOut = Line("[M2]", P(50, -40), P(50, 40)) with { Yielding = true };
        Assert.Equal("[M5]", TrafficRules.Blockers(wantsOut, new[] { home }).Single().Tag, "the leaving one waits for it");
    }

    public static void OfTwoMinersOnTheWayHomeTheNearerOneGoesFirst()
    {
        Claim near = Line("[M1]", P(0), P(100)) with { Remaining = 100 };
        Claim far = Line("[M5]", P(50, -40), P(50, 40)) with { Remaining = 300 };
        Assert.Equal(0, TrafficRules.Blockers(near, new[] { far }).Count, "the near one does not wait");
        Assert.Equal("[M1]", TrafficRules.Blockers(far, new[] { near }).Single().Tag, "the far one waits for the near one");
    }

    public static void AMinerAtWorkOrInFlightStillHoldsAMinerOnItsWayHome()
    {
        Claim home = Line("[M5]", P(0), P(100)) with { Remaining = 300 };
        Assert.Equal(1, TrafficRules.Blockers(home, new[] { Line("[M2]", P(50, -40), P(50, 40)) }).Count, "a miner in flight");
    }

    public static void AMinerFliesOnUntilItIsFiftyMetresFromTheRoomItMustNotEnter()
    {
        Claim home = Line("[M5]", P(-300), P(100)) with { Remaining = 400 };
        Claim ahead = Stands("[M1]", P(50));
        List<Claim> others = new() { ahead };
        List<Blocker> blockers = TrafficRules.Blockers(home, others);
        Assert.Equal(1, blockers.Count, "its way crosses the other ship");
        Assert.Equal(0, TrafficRules.Close(home, others, blockers).Count, "350 m away: it flies on");
        Claim middle = home with { Path = new[] { P(-60), P(100) } };
        Assert.Equal(0, TrafficRules.Close(middle, others, blockers).Count, "110 m away: it still flies on");
        Claim near = home with { Path = new[] { P(-10), P(100) } };
        Assert.Equal(1, TrafficRules.Close(near, others, blockers).Count, "60 m away, 68 m is the stop: it waits here");
    }

    private static Dictionary<string, IReadOnlyList<string>> Waits(params (string Tag, string For)[] waits) =>
        waits.ToDictionary(w => w.Tag, w => (IReadOnlyList<string>)w.For.Split(' '));

    public static void TwoThatWaitForEachOtherStopTogetherAfterAMinute()
    {
        MutualWait watch = new();
        Assert.Equal(0, watch.Update(Waits(("a", "b"), ("b", "a c")), 59).Count, "not yet");
        Assert.Equal("a b", string.Join(" ", watch.Update(Waits(("a", "b"), ("b", "a c")), 1).OrderBy(t => t)));
    }

    public static void WaitingForAMinerThatDoesNotWaitMayLastAsLongAsItTakes()
    {
        MutualWait watch = new();
        Assert.Equal(0, watch.Update(Waits(("a", "b")), 600).Count, "b is drilling");
        Assert.Equal(0, watch.Update(Waits(("a", "b"), ("c", "a")), 600).Count, "a chain, no ring");
    }

    public static void ARingOfThreeCountsAndABrokenRingStartsAgain()
    {
        MutualWait watch = new();
        Dictionary<string, IReadOnlyList<string>> ring = Waits(("a", "b"), ("b", "c"), ("c", "a"));
        Assert.Equal(0, watch.Update(ring, 40).Count);
        Assert.Equal(0, watch.Update(Waits(("a", "b")), 1).Count, "broken");
        Assert.Equal(0, watch.Update(ring, 40).Count, "counted from the start");
        Assert.Equal(3, watch.Update(ring, 20).Count);
    }
}
