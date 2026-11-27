using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class GapTests
{
    public static void ThePathIsTheShipBoxFlownAhead()
    {
        // Ship box 5 x 3 x 8: front at 4, half width 2.5, half height 1.5, margin 0.5.
        static bool In(double along, double a, double b) => GapRules.InPath(along, a, b, 4, 12, 2.5, 1.5, 0.5);
        Assert.True(In(4, 0, 0), "at the front");
        Assert.True(In(16, 3, -2), "the far corner with the margin");
        Assert.False(In(3.9, 0, 0), "beside the ship is not ahead");
        Assert.False(In(16.1, 0, 0), "beyond the range");
        Assert.False(In(8, 3.1, 0), "too far to the side");
        Assert.False(In(8, 0, 2.1), "too high");
    }

    public static void TheNearerRockCounts()
    {
        Assert.True(GapRules.Nearer(null, null) == null, "nothing seen");
        Assert.True(GapRules.Nearer(7, null) == 7, "only one source");
        Assert.True(GapRules.Nearer(null, 9) == 9, "only the other");
        Assert.True(GapRules.Nearer(7, 5) == 5, "both");
    }

    public static void AGapStartsSlowAndLooseItemsLimitTheSpeed()
    {
        static double Cap(double along, double? loose) => GapRules.SpeedCap(10, along, 9, 1, loose, 5);
        Assert.Near(1, Cap(0, null), "still in the tunnel");
        Assert.Near(10, Cap(9, null), "out of the tunnel");
        Assert.Near(5, Cap(20, 30), "a loose item ahead");
        Assert.Near(10, Cap(30, 30), "past it");
        Assert.Near(1, Cap(5, 30), "the slow start is slower still");
        Assert.Near(2, GapRules.SpeedCap(2, 5, 0, 2, 30, 5), "a slow leg stays as it is");
    }

    public static void TheGapNumbersFitTogether()
    {
        Assert.True(MiningScenario.GapLookAhead > MiningScenario.RockStandOff, "travel must not end where it starts");
        Assert.True(MiningScenario.GapSlowDistance > 8, "the whole ship is out before it speeds up");
        Assert.Equal("Moving 70 / 127 m", FlightText.Travelling(70.2, 126.69));
    }
}
