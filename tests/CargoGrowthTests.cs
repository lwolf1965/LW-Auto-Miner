namespace LwAutoMiner.Tests;

using ClientPlugin.Flight;

public static class CargoGrowthTests
{
    private static CargoLoad Load(double kg, double max = 100_000) => new(kg, max);

    public static void SlowDrillsAreNotStoppedEarly()
    {
        CargoGrowth growth = new();
        double kg = 50_000;
        for (int i = 0; i < 20; i++, kg += 5)
            Assert.False(growth.FullSoon(Load(kg), 0.5), $"step {i}");
        Assert.Near(10, growth.RateKgPerSecond, "kg/s");
    }

    public static void AFastFlowStopsBeforeTheLimit()
    {
        CargoGrowth growth = new();
        double kg = 60_000;
        bool stopped = false;
        for (int i = 0; i < 100 && !stopped; i++, kg += 2_000)   // 4 t/s, like a mod with a multiplied flow
            stopped = growth.FullSoon(Load(kg), 0.5);
        Assert.True(stopped, "stopped");
        Assert.True(kg < 100_000, $"at {kg}");
        Assert.True(kg + 4_000 * CargoGrowth.ReserveSeconds >= 100_000 - 4_000, $"not far too early: {kg}");
    }

    public static void NeedsASpanBeforeItTrustsTheRate()
    {
        CargoGrowth growth = new();
        Assert.False(growth.FullSoon(Load(99_000), 0.5), "first look");
        Assert.False(growth.FullSoon(Load(99_900), 0.5), "0.5 s of span");
    }

    public static void NoLimitOrNoGrowthNeverStops()
    {
        CargoGrowth growth = new();
        for (int i = 0; i < 10; i++) Assert.False(growth.FullSoon(new CargoLoad(90_000 + i * 1000, null), 0.5), "unknown max");
        CargoGrowth still = new();
        for (int i = 0; i < 10; i++) Assert.False(still.FullSoon(Load(99_000), 0.5), "no growth");
        CargoGrowth falling = new();
        for (int i = 0; i < 10; i++) Assert.False(falling.FullSoon(Load(99_000 - i * 1000), 0.5), "unloading");
    }
}
