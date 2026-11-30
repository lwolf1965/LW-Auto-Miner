using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

/// <summary>The check at the connector that the home keeps its antenna link without the miner.</summary>
public static class HomeLinkTests
{
    private const double Tick = 0.1;

    /// <summary>The verdict and when it came, for a link that is on while <paramref name="on"/> says so.</summary>
    private static (HomeLinkVerdict Verdict, double At) Run(HomeLinkRule rule, System.Func<double, bool> on)
    {
        for (int i = 1; i <= 200; i++)
        {
            HomeLinkVerdict verdict = rule.Update(on(i * Tick), Tick);
            if (verdict != HomeLinkVerdict.Wait) return (verdict, i * Tick);
        }
        return (HomeLinkVerdict.Wait, 20);
    }

    public static void ALinkThatStaysOnLetsTheMinerGoAfterTheHold()
    {
        (HomeLinkVerdict verdict, double at) = Run(new HomeLinkRule(), _ => true);
        Assert.Equal(HomeLinkVerdict.Held, verdict);
        Assert.True(at > HomeLinkRule.HoldSeconds - Tick && at < HomeLinkRule.HoldSeconds + 2 * Tick, "after " + at);
    }

    public static void AHomeThatLosesPowerIsFound()
    {
        (HomeLinkVerdict verdict, double at) = Run(new HomeLinkRule(), t => t < 1.5);
        Assert.Equal(HomeLinkVerdict.Lost, verdict);
        Assert.True(at < HomeLinkRule.HoldSeconds, "after " + at);
    }

    public static void AShortDropIsNotALoss() =>
        Assert.Equal(HomeLinkVerdict.Held, Run(new HomeLinkRule(), t => t is < 1 or > 2).Verdict);

    public static void ADropAtTheEndOfTheHoldIsStillJudged() =>
        Assert.Equal(HomeLinkVerdict.Lost, Run(new HomeLinkRule(), t => t < 4.5).Verdict);

    public static void ResetStartsTheHoldAgain()
    {
        HomeLinkRule rule = new();
        for (int i = 0; i < 40; i++) rule.Update(true, Tick);
        rule.Reset();
        Assert.True(Run(rule, _ => true).At > HomeLinkRule.HoldSeconds - Tick, "the full hold again");
    }
}
