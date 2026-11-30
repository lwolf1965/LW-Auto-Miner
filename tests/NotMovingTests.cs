using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

/// <summary>When a miner counts as held after the disconnect.</summary>
public static class NotMovingTests
{
    private const double Step = 1.0 / 60;

    /// <summary>Ticks for <paramref name="seconds"/> at one distance and counts how often the miner is held.</summary>
    private static int Held(NotMovingRule rule, double seconds, double moved)
    {
        int times = 0;
        for (double t = 0; t < seconds; t += Step)
            if (rule.Held(Step, moved)) times++;
        return times;
    }

    public static void NothingIsSaidBeforeTheTimeIsUp()
    {
        NotMovingRule rule = new();
        Assert.Equal(0, Held(rule, NotMovingRule.Seconds - 0.1, 0.004));
        Assert.False(rule.Looked);
    }

    public static void AMinerStillAtTheDockIsHeldOnce()
    {
        NotMovingRule rule = new();
        Assert.Equal(1, Held(rule, 20, 0.004));
        Assert.True(rule.Looked);
    }

    public static void AMinerThatLeftIsNotLookedAtAgain()
    {
        NotMovingRule rule = new();
        Assert.Equal(0, Held(rule, NotMovingRule.Seconds + 0.1, 3));
        Assert.Equal(0, Held(rule, 20, 0), "later stops are for the leg");
    }

    public static void TheLimitItself()
    {
        Assert.Equal(1, Held(new NotMovingRule(), 6, NotMovingRule.Distance - 0.001));
        Assert.Equal(0, Held(new NotMovingRule(), 6, NotMovingRule.Distance));
    }
}
