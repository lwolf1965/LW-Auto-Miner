using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>The tooltip on a miner's name: its numbers and, word for word, its texts.</summary>
public static class TooltipTests
{
    private const double OneG = ThrustRules.StandardGravity;

    /// <summary>[M1] from the flight log of 30 Nov, with made-up block data.</summary>
    internal static MinerFacts M1(double gravity) => new()
    {
        ShipMass = 20465, Cargo = 0, CargoLimit = 230934, Storage = 400000,
        DrillDirectionClear = true,
        Thrust = new ShipThrust(145145, 145145, 164986, 164986, 182886, 164986),
        MinSpeed = 0.005, Gravity = gravity,
        Thrusters = new[] { new ThrusterGroup(ThrusterKind.Electric, 20, 21), new ThrusterGroup(ThrusterKind.Hydrogen, 2, 2) },
        Gyroscopes = new BlockCount(3, 3), Battery = 0.996, Hydrogen = null,
        OtherPower = new[] { new NamedCount("Solar Panel 5 m", 2) }, PowerDraw = 2385.4,
        Drills = new BlockCount(6, 6), DrillArea = new DrillArea(10.24, 3.5),
        HasOreDetector = true, DetectorRange = 500, HasAntenna = true, Mothers = new[] { "Base" },
    };

    private static string Lines(SheetSection section) =>
        section.Title + ": " + string.Join("; ", section.Lines.Select(l => $"{l.Label}={l.Value}{(l.Bad ? "!" : "")}"));

    public static void MassRowsOfAnEmptyShip()
    {
        MinerSheet sheet = MinerSheet.Of(M1(0), UiTexts.Current);
        Assert.Equal("Mass and cargo: Ship mass=20.5 t; Full mass (ship + cargo limit)=251.4 t; Cargo limit=230.9 t; Storage=400.0 t",
            Lines(sheet.Mass));
    }

    public static void FullMassIsTheShipAndTheMostCargoItMayCarry()
    {
        // The cargo on board does not change it; M12 on 2 Dec: ship 12.3 t, limit 34 t, full 46.3 t.
        MinerSheet sheet = MinerSheet.Of(M1(0) with { ShipMass = 14808, Cargo = 84000 }, UiTexts.Current);
        Assert.Equal("245.7 t", sheet.Mass.Lines[1].Value);
        MinerSheet unknown = MinerSheet.Of(M1(0) with { CargoLimit = null }, UiTexts.Current);
        Assert.Equal("Ship mass", unknown.Mass.Lines[0].Label);
        Assert.Equal("Storage", unknown.Mass.Lines[1].Label);
    }

    public static void RightSideTexts()
    {
        MinerSheet sheet = MinerSheet.Of(M1(0), UiTexts.Current);
        Assert.Equal(null, sheet.Problems);
        Assert.Equal("Engines and power: Thrusters electric=20 / 21; Thrusters hydrogen=2 / 2; Gyroscopes=3 / 3; " +
                     "Battery=100%; Hydrogen=–; Other power=Solar Panel 5 m × 2; Power draw=2 385 kW",
            Lines(sheet.Right[0]));
        Assert.Equal("Mining: Drills=6 / 6; Drill area=10.2 × 3.5 m; Ore detector=500 m", Lines(sheet.Right[1]));
        Assert.Equal("Link: Antenna=present; Registration grid=Base", Lines(sheet.Right[2]));
    }

    public static void InSpaceTheTonnesAreTheMaxCargo()
    {
        ThrustSheet thrust = MinerSheet.Of(M1(0), UiTexts.Current).Thrust;
        Assert.Equal("Thrust along drills|kN|Space|Space: max cargo",
            string.Join("|", thrust.Title, thrust.ThrustHeading, thrust.MaxHeading, thrust.Note));
        Assert.Equal("Ahead,Back,Left,Right,Up,Down", string.Join(",", thrust.Lines.Select(l => l.Direction)));
        Assert.Equal("145", thrust.Lines[0].Thrust);
        // The weakest direction gives the cargo limit of the ship: 230 t in the flight log too.
        Assert.Equal("230 t,230 t,265 t,265 t,296 t,265 t", string.Join(",", thrust.Lines.Select(l => l.Max)));
        Assert.Equal("Ahead,Back", string.Join(",", thrust.Lines.Where(l => l.Weakest).Select(l => l.Direction)));
        Assert.False(thrust.Lines.Any(l => l.MaxBad));
    }

    public static void InGravityTheTonnesAreTheMassHeld()
    {
        ThrustSheet thrust = MinerSheet.Of(M1(OneG), UiTexts.Current).Thrust;
        Assert.Equal("1.00 g|1.00 g: total mass held", thrust.MaxHeading + "|" + thrust.Note);
        Assert.Equal("14.8 t", thrust.Lines[0].Max);
        Assert.Equal("18.6 t", thrust.Lines[4].Max);
        // 20.5 t of ship: no direction holds it.
        Assert.True(thrust.Lines.All(l => l.MaxBad));
    }

    /// <summary>[M10], 30 Nov: 160 kN down, 560 up, 120 the other four.</summary>
    public static void TheDirectionTheShipMayMissIsYellowNotWeakest()
    {
        MinerFacts m10 = M1(OneG) with
        {
            ShipMass = 12566, Thrust = new ShipThrust(120000, 120000, 120000, 120000, 560000, 160000),
            MayMiss = ShipDirection.Down
        };
        ThrustLine down = MinerSheet.Of(m10, UiTexts.Current).Thrust.Lines[5];
        Assert.False(down.Allowed || down.Weakest || down.MaxBad, "empty: nothing wrong with it");
        ThrustSheet heavy = MinerSheet.Of(m10 with { Cargo = 10000 }, UiTexts.Current).Thrust;
        Assert.True(heavy.Lines[5].Allowed, "16.3 t held, the ship weighs 22.6 t");
        Assert.True(heavy.Lines[0].MaxBad && !heavy.Lines[0].Allowed, "the others stay red");

        MinerFacts none = m10 with { Thrust = new ShipThrust(120000, 120000, 120000, 120000, 560000, 0) };
        ThrustSheet sheet = MinerSheet.Of(none, UiTexts.Current).Thrust;
        Assert.True(sheet.Lines[5].Allowed, "missing");
        Assert.Equal("Ahead,Back,Left,Right", string.Join(",", sheet.Lines.Where(l => l.Weakest).Select(l => l.Direction)));
    }

    public static void RedOnlyBelowTheFullMass()
    {
        // 0.8 g: 145 kN holds 18.5 t, 165 kN 21.0 t, the ship weighs 20.5 t.
        ThrustSheet thrust = MinerSheet.Of(M1(0.8 * OneG), UiTexts.Current).Thrust;
        Assert.Equal("Ahead,Back", string.Join(",", thrust.Lines.Where(l => l.MaxBad).Select(l => l.Direction)));
        ThrustSheet loaded = MinerSheet.Of(M1(0.8 * OneG) with { Cargo = 1000 }, UiTexts.Current).Thrust;
        Assert.Equal("Ahead,Back,Left,Right,Down", string.Join(",", loaded.Lines.Where(l => l.MaxBad).Select(l => l.Direction)));
    }

    public static void VeryWeakGravityIsSpace()
    {
        Assert.Equal("Space", MinerSheet.Of(M1(0.05), UiTexts.Current).Thrust.MaxHeading);
        Assert.Equal("0.05 g", MinerSheet.Of(M1(0.05 * OneG), UiTexts.Current).Thrust.MaxHeading);
    }

    public static void WhatCannotBeReadIsLeftOut()
    {
        MinerFacts facts = M1(0) with
        {
            ShipMass = null, CargoLimit = null, MinSpeed = null, PowerDraw = null, OtherPower = null,
            DrillArea = null, DetectorRange = null
        };
        MinerSheet sheet = MinerSheet.Of(facts, UiTexts.Current);
        Assert.Equal("Mass and cargo: Storage=400.0 t", Lines(sheet.Mass));
        Assert.Equal(null, sheet.Thrust.MaxHeading);
        Assert.True(sheet.Thrust.Lines.All(l => l.Max == null));
        Assert.Equal("Mining: Drills=6 / 6", Lines(sheet.Right[1]));
        Assert.False(sheet.Right[0].Lines.Any(l => l.Label is "Power draw" or "Other power"));
    }

    public static void NoOtherPowerSaysNone()
    {
        MinerSheet sheet = MinerSheet.Of(M1(0) with { OtherPower = new List<NamedCount>() }, UiTexts.Current);
        Assert.Equal("none", sheet.Right[0].Lines.Single(l => l.Label == "Other power").Value);
    }

    public static void ProblemsAreListed()
    {
        MinerFacts facts = M1(0) with
        {
            HasAntenna = false, HasOreDetector = false, Mothers = new List<string>(),
            MissingThrust = new[] { ShipDirection.Forward, ShipDirection.Up }
        };
        MinerSheet sheet = MinerSheet.Of(facts, UiTexts.Current);
        Assert.Equal("Problems", sheet.ProblemsTitle);
        Assert.Equal("No antenna · No ore detector · No thrust: Ahead, Up", sheet.Problems);
        Assert.Equal("Link: Antenna=not found!; Registration grid=not found!", Lines(sheet.Right[2]));
    }

    public static void AnUnclearDrillDirectionHasNoThrustTable()
    {
        MinerSheet sheet = MinerSheet.Of(
            M1(0) with { DrillDirectionClear = false, Thrust = null, DrillArea = null }, UiTexts.Current);
        Assert.Equal("Drill direction unclear", sheet.Problems);
        Assert.Equal(null, sheet.Thrust);
    }

    public static void ThrustIsSeenAlongTheDrills()
    {
        // Grid: forward 1, back 2, left 3, right 4, up 5, down 6.
        ShipThrust grid = new(1, 2, 3, 4, 5, 6);
        Assert.Equal(grid, ThrustRules.AlongDrills(grid, new Vector3(0, 0, -1)));
        // Drills look to grid back: ahead is the grid's back, and left and right change places.
        Assert.Equal(new ShipThrust(2, 1, 4, 3, 5, 6), ThrustRules.AlongDrills(grid, new Vector3(0, 0, 1)));
        // Drills look down: "up" is the grid's back, as for the drill lines, and right is the grid's left.
        Assert.Equal(new ShipThrust(6, 5, 4, 3, 2, 1), ThrustRules.AlongDrills(grid, new Vector3(0, -1, 0)));
    }
}
