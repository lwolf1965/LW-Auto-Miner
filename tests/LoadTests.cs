using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class LoadLimitsTests
{
    private static ShipThrust All(double n) => new(n, n, n, n, n, n);

    public static void WeakestOfSixDirections() =>
        Assert.Equal(2.0, new ShipThrust(9, 8, 7, 6, 2, 5).Weakest);

    public static void FirstMissingDirectionInAgreedOrder()
    {
        Assert.Equal<ShipDirection?>(null, All(100).FirstMissingDirection);
        Assert.Equal<ShipDirection?>(ShipDirection.Forward, All(0).FirstMissingDirection);
        Assert.Equal<ShipDirection?>(ShipDirection.Back, new ShipThrust(100, 0, 0, 100, 100, 100).FirstMissingDirection);
        Assert.Equal<ShipDirection?>(ShipDirection.Left, new ShipThrust(100, 100, 0.5, 100, 100, 100).FirstMissingDirection, "under 1 N is none");
        Assert.Equal<ShipDirection?>(ShipDirection.Right, (All(100) with { Right = 0 }).FirstMissingDirection);
        Assert.Equal<ShipDirection?>(ShipDirection.Up, (All(100) with { Up = 0 }).FirstMissingDirection);
        Assert.Equal<ShipDirection?>(ShipDirection.Down, (All(100) with { Down = 0 }).FirstMissingDirection);
    }

    /// <summary>Numbers of Lone's miner as logged in game: weakest thrust 53,702, ship weight 14,358.</summary>
    public static void LoggedMinerGivesTheAgreedSafeMaximum()
    {
        var maxMass = LoadLimits.MaxMassAnyAngle(All(53_702), 0.005);
        Assert.Equal(103_349.0, System.Math.Floor(maxMass), "start limit at any angle");
        var cargo = LoadLimits.MaxCargo(maxMass, totalMass: 117_418, cargoMass: 103_060);
        Assert.True(System.Math.Abs(cargo - 78_657) < 2, $"safe max cargo was {cargo:0}");
    }

    public static void MaxCargoIsNeverNegative() => Assert.Equal(0.0, LoadLimits.MaxCargo(1_000, 5_000, 100));

    public static void TonnesRoundAgainstThePlayer()
    {
        var load = new CargoLoad(104_001, 78_999);
        Assert.Equal(105.0, load.Tonnes, "cargo rounds up");
        Assert.Equal(78.0, load.MaxTonnes.Value, "maximum rounds down");
        Assert.True(load.OverMax);
    }

    public static void ExactlyAtTheMaximumIsAllowed() => Assert.False(new CargoLoad(78_000, 78_000).OverMax);

    public static void UnknownMaximumDoesNotRefuse()
    {
        var load = new CargoLoad(1_000_000, null);
        Assert.False(load.OverMax);
        Assert.Equal(null, load.MaxTonnes);
    }
}
