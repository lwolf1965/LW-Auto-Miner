using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class TestRestartTests
{
    private static CargoLoad Load(double tonnes) => new(tonnes * 1000, 140_700);

    public static void ItRestartsWhenTheCargoWasStillForTenSecondsWithRoom()
    {
        TestRestartRule rule = new();
        Assert.False(rule.Ready(Load(84), true, 0.5), "first look");
        Assert.False(rule.Ready(Load(84), true, 9.9), "not yet");
        Assert.True(rule.Ready(Load(84), true, 0.2), "ten seconds");
    }

    public static void ChangingCargoStartsTheTimeAgain()
    {
        TestRestartRule rule = new();
        rule.Ready(Load(139), true, 0.5);
        rule.Ready(Load(120), true, 9.9);
        Assert.False(rule.Ready(Load(100), true, 0.5), "still unloading");
        Assert.False(rule.Ready(Load(100), true, 9.9), "counted from the last change");
        Assert.True(rule.Ready(Load(100), true, 0.2), "unloading ended");
    }

    public static void ItNeedsTenTonnesFree()
    {
        TestRestartRule rule = new();
        rule.Ready(Load(131), true, 0.5);
        Assert.False(rule.Ready(Load(131), true, 60), "9 t free");
        rule.Ready(Load(130), true, 0.5);
        Assert.True(rule.Ready(Load(130), true, 10), "10 t free");
        TestRestartRule unknown = new();
        unknown.Ready(new CargoLoad(40_000, null), true, 0.5);
        Assert.False(unknown.Ready(new CargoLoad(40_000, null), true, 60), "no maximum, hold not empty");
    }

    public static void WithoutAMaximumAnEmptyHoldRestarts()
    {
        // The thrusters are off in the dock (an automation block), so the thrust limit cannot be read (M5, 11 Dec).
        TestRestartRule rule = new();
        Assert.False(rule.Ready(new CargoLoad(0, null), true, 0.5), "first look");
        Assert.True(rule.Ready(new CargoLoad(0, null), true, 10), "empty and still for ten seconds");
        TestRestartRule stays = new();
        stays.Ready(new CargoLoad(400, null), true, 0.5);
        Assert.True(stays.Ready(new CargoLoad(400, null), true, 10), "400 kg of other items stay");
    }

    public static void OnlyANormalTripRepeatsAndOnlyWhileDocked()
    {
        Assert.True(TestRestartRule.Repeats(true, false, false), "normal");
        Assert.False(TestRestartRule.Repeats(false, false, false), "no rock, never drilled");
        Assert.False(TestRestartRule.Repeats(true, true, false), "dock");
        Assert.False(TestRestartRule.Repeats(true, false, true), "stuck");
        TestRestartRule rule = new();
        rule.Ready(Load(0), true, 0.5);
        Assert.False(rule.Ready(Load(0), false, 60), "not connected");
        Assert.False(rule.Ready(Load(0), true, 0.5), "the time starts again");
    }
}
