using System;
using ClientPlugin.Flight;
using ClientPlugin.Localization;

namespace LwAutoMiner.Tests;

/// <summary>The power a miner needs to fly, with the ships and the measured draws of the flight log of 1 Dec.</summary>
public static class FlightPowerTests
{
    // The game's direction numbers: two per axis.
    private const int Forward = 0, Backward = 1, Left = 2, Right = 3, Up = 4, Down = 5;
    private const double Small = 75, Large = 650, Battery = 1600;

    /// <summary>[M10]: 30 small and 4 large atmospheric thrusters; gyros, ore detector and antenna take 85 kW.</summary>
    private static FlightPowerSum M10(int batteries)
    {
        FlightPowerSum sum = new();
        sum.AddThruster(Forward, 3 * Small);
        sum.AddThruster(Backward, 3 * Small);
        sum.AddThruster(Left, 3 * Small);
        sum.AddThruster(Right, 3 * Small);
        sum.AddThruster(Up, 14 * Small);
        sum.AddThruster(Up, 4 * Large);
        sum.AddThruster(Down, 4 * Small);
        sum.AddOther(85);
        for (int i = 0; i < batteries; i++) sum.AddSupply(Battery);
        return sum;
    }

    public static void NeedIsTheLargerWayOfEachAxisAndTheOtherBlocks()
    {
        // The draw of the same ship with enough batteries: 4185 kW.
        Assert.Equal(4185.0, M10(4).Total.Need);
        Assert.Equal(6400.0, M10(4).Total.Supply);
    }

    public static void TheMinerWithDrillsDownNeedsItsMeasuredDraw()
    {
        FlightPowerSum m12 = new();
        m12.AddThruster(Up, 2 * Large);
        m12.AddThruster(Left, 9 * Small);
        m12.AddThruster(Right, 8 * Small);
        m12.AddThruster(Forward, 6 * Small);
        m12.AddThruster(Backward, 6 * Small);
        m12.AddOther(75);
        Assert.Equal(2500.0, m12.Total.Need);
    }

    public static void OneBatteryIsTooFewAndThreeAreEnough()
    {
        Assert.False(M10(1).Total.Enough);
        Assert.False(M10(2).Total.Enough);
        Assert.True(M10(3).Total.Enough);
    }

    public static void SupplyEqualToTheNeedIsEnough()
    {
        Assert.True(new FlightPower(4185, 4185).Enough);
        Assert.True(new FlightPower(4185, 4184.8).Enough);
        Assert.False(new FlightPower(4185, 4184).Enough);
    }

    public static void TheRefusalShowsSupplyAndNeed() =>
        Assert.Equal("Not ready: power 1600/4185 kW",
            FlightText.Refused(new StartRefusal(StartProblem.LowPower, Power: M10(1).Total)));

    public static void TheTooltipRowIsRedWhenTheSupplyIsShort()
    {
        SheetLine low = FlightPowerRow(M10(1).Total);
        Assert.Equal("4 185 of 1 600 kW", low.Value);
        Assert.True(low.Bad);
        SheetLine enough = FlightPowerRow(M10(4).Total);
        Assert.Equal("4 185 of 6 400 kW", enough.Value);
        Assert.False(enough.Bad);
    }

    private static SheetLine FlightPowerRow(FlightPower power)
    {
        MinerSheet sheet = MinerSheet.Of(TooltipTests.M1(0) with { FlightPower = power }, UiTexts.Current);
        foreach (SheetLine line in sheet.Right[0].Lines)
            if (line.Label == "Flight power") return line;
        return default;
    }

    public static void OnlyAClearMovementInTheDockWaitIsADrift()
    {
        Assert.False(DockDriftRule.Drifts(0));
        Assert.False(DockDriftRule.Drifts(DockDriftRule.MaxSpeed));
        Assert.True(DockDriftRule.Drifts(0.31));
    }

    public static void SwitchedOffThrustersCountForTheirAxis()
    {
        // M1 parked with its thrusters off (3 Dec): no thrust in any direction.
        ShipThrust none = new(0, 0, 0, 0, 0, 0);
        Assert.Equal(6, ThrustCover.Missing(none, null, Array.Empty<int>()).Count);
        Assert.Equal(0, ThrustCover.Missing(none, null, new[] { Forward, Left, Up }).Count);
        // Only one axis covered: the other four stay missing.
        Assert.Equal("Left|Right|Up|Down", string.Join("|", ThrustCover.Missing(none, null, new[] { Backward })));
        // Thrust that is already there needs no cover; a direction gravity makes needless is skipped.
        ShipThrust half = new(0, 0, 9e6, 9e6, 9e6, 0);
        Assert.Equal("Forward|Back", string.Join("|", ThrustCover.Missing(half, ShipDirection.Down, Array.Empty<int>())));
    }
}
