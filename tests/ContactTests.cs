using System;
using ClientPlugin.Flight;
using ClientPlugin.Ui;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class ContactTests
{
    private static readonly FlightSample Good = new(Along: 5, SpeedAlong: 1, Speed: 1, SideDrift: 0, RotationDegrees: 0, MotherSpeed: 0, Seconds: 5);
    private static readonly LegProfile Leg = MiningScenario.Drilling(100);

    public static void AStretchThatBeginsTurnedMayStillTurnThreeDegreesMore()
    {
        Assert.Equal(StopReason.None, FlightMath.CheckLimits(Good with { RotationDegrees = 5.9 }, Leg, 0.25, 3), "inside");
        Assert.Equal(StopReason.Rotated, FlightMath.CheckLimits(Good with { RotationDegrees = 6.1 }, Leg, 0.25, 3), "outside");
        Assert.Equal(StopReason.Rotated, FlightMath.CheckLimits(Good with { RotationDegrees = 3.1 }, Leg, 0.25), "no allowance");
    }

    public static void OnlyOffLineAndRotationAreContact()
    {
        foreach (StopReason reason in Enum.GetValues(typeof(StopReason)))
            Assert.Equal(reason is StopReason.OffLine or StopReason.Rotated, FlightMath.IsContactLimit(reason), reason.ToString());
    }

    public static void TheHeadingHoldTurnsTheShipBackFromAnySide()
    {
        var heading = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 2.4f);
        foreach (var axis in new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1), Vector3.Normalize(new Vector3(-1, 1, -2)) })
        {
            var ship = Quaternion.CreateFromAxisAngle(axis, 0.05f) * heading;
            for (var i = 0; i < 300; i++)
            {
                var local = Attitude.LocalRate(ship, heading, FlightLimits.HeadingGain, FlightLimits.TurnMaxRate);
                Assert.True(local.Length() <= FlightLimits.TurnMaxRate + 1e-5);
                var world = Vector3.Transform(local, ship); // the rate is in the ship's own axes
                var speed = world.Length();
                if (speed > 1e-9f) ship = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(world / speed, speed / 60) * ship);
            }
            Assert.Near(0, Attitude.Error(ship, heading).Radians, "back on the heading");
        }
        Assert.Near(0, Attitude.LocalRate(heading, heading, 2, 0.3).Length(), "no turn when on it");
    }

    public static void ALimitInTheEscapeCircleIsStuckAgain() =>
        Assert.Equal(FlightState.Stuck, Transitions.Next(FlightState.NoseCircle, FlightSignal.Blocked));

    public static void TheOreDropdownShowsTheMinedOreThenTheLastPickThenTheFirst()
    {
        OreName Ore(string key) => new(key, key.Replace("Ore", ""));
        var detected = new[] { Ore("CobaltOre"), Ore("CopperOre"), Ore("IceOre") };
        Assert.Equal(0, OreChoice.For(detected, null, null).Index, "first");
        Assert.Equal(1, OreChoice.For(detected, null, "CopperOre").Index, "picked");
        Assert.Equal(2, OreChoice.For(detected, new OreName("IceOre", "other label"), "CopperOre").Index, "mined wins");
        Assert.Equal(3, OreChoice.For(detected, new OreName("IceOre", "other label"), null).Items.Count, "found by its key");
        Assert.Equal(0, OreChoice.For(detected, null, "GoldOre").Index, "picked ore not detected");
        var gone = OreChoice.For(detected, Ore("GoldOre"), null);
        Assert.Equal("GoldOre", gone.Items[gone.Index].Key, "mined ore not detected any more");
        Assert.Equal("Gold", gone.Items[gone.Index].ToString(), "the dropdown shows the label");
        var empty = OreChoice.For(Array.Empty<OreName>(), null, "IceOre");
        Assert.Equal(OreChoice.None, empty.Items[empty.Index], "nothing detected");
    }
}
