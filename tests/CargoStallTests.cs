using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

/// <summary>A hold that is full by space while the mass limit is not reached.</summary>
public static class CargoStallTests
{
    private static CargoLoad Load(double kg) => new(kg, 3_228_167);

    public static void CollectingWithoutGainNearTheLimitIsFull()
    {
        // 4 Dec 19:36: M5 held 3,175,819 of 3,228,167 kg of ice and took in nothing.
        CargoStall stall = new();
        Assert.False(stall.Full(Load(3_175_819), 0.5), "first reading");
        for (int i = 0; i < 59; i++) Assert.False(stall.Full(Load(3_175_819), 0.5), "under 30 s");
        Assert.True(stall.Full(Load(3_175_819), 0.5), "30 s without gain");
    }

    public static void ACargoThatGrowsIsNotFull()
    {
        CargoStall stall = new();
        double kg = 3_000_000;
        for (int i = 0; i < 400; i++) Assert.False(stall.Full(Load(kg += 3000), 0.5), "growing");
    }

    public static void NoGainFarFromTheLimitIsJustNoOre()
    {
        CargoStall stall = new();
        for (int i = 0; i < 400; i++) Assert.False(stall.Full(Load(100_000), 0.5), "3 % of the limit");
        Assert.False(new CargoStall().Full(new CargoLoad(3_000_000, null), 100), "no limit known");
    }
}
