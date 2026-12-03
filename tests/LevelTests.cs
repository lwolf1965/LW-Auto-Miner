using System;
using System.IO;
using System.Xml.Serialization;
using ClientPlugin;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>A miner with its drills down: the drill setting and the level way.</summary>
public static class LevelTests
{
    private static readonly Vector3 Front = new(0, 0, -1);
    private static readonly Vector3 Top = new(0, 1, 0);
    private static readonly Vector3 Bottom = new(0, -1, 0);

    public static void TheDrillSideIsSeenFromGravity()
    {
        // Gravity pulls along grid -Y, the cabin looks any way: only the drills against gravity count.
        Assert.Equal(DrillSide.Front, DrillSides.Of(Front, Bottom));
        Assert.Equal(DrillSide.Front, DrillSides.Of(-Front, Bottom));
        Assert.Equal(DrillSide.Front, DrillSides.Of(new Vector3(1, 0, 0), Bottom));
        Assert.Equal(DrillSide.Down, DrillSides.Of(Bottom, Bottom));
        Assert.Equal(DrillSide.Up, DrillSides.Of(Top, Bottom));
        // Gravity along grid Z: the same ship, docked another way.
        Assert.Equal(DrillSide.Down, DrillSides.Of(Front, new Vector3(0, 0, -9.8f)));
        // No gravity: always front.
        Assert.Equal(DrillSide.Front, DrillSides.Of(Bottom, Vector3.Zero));
    }

    public static void OnlyTheSettingThatMatchesTheDrillsFits()
    {
        foreach (DrillSide side in Enum.GetValues<DrillSide>())
        {
            Assert.Equal(side == DrillSide.Front, DrillSides.Fits(DrillSetting.Front, side), $"front, {side}");
            Assert.Equal(side == DrillSide.Down, DrillSides.Fits(DrillSetting.Down, side), $"down, {side}");
        }
    }

    public static void TheCruiseIsOverTheHigherOfDockAndOre()
    {
        Vector3 up = new(0, 1, 0);
        Assert.Near(130, LevelRoute.Climb(new Vector3(0, 30, 0), new Vector3(500, -80, 0), up, 100), "dock higher");
        Assert.Near(150, LevelRoute.Climb(new Vector3(0, -20, 0), new Vector3(500, 50, 0), up, 100), "ore higher");
        Assert.Near(0, LevelRoute.Climb(new Vector3(0, -300, 0), new Vector3(0, -200, 0), up, 100), "never down");
    }

    public static void TheLevelPartHasNoHeight()
    {
        Vector3 across = LevelRoute.Across(new Vector3(30, -70, 40), new Vector3(0, 1, 0));
        Assert.Near(50, across.Length(), "length");
        Assert.Near(0, across.Y, "height");
    }

    public static void LevelHasTheDrillsDownAndTheCockpitToTheGoal()
    {
        Vector3 down = Vector3.Normalize(new Vector3(0.3f, -0.9f, -0.2f));
        Vector3 goal = new(120, -40, 300);
        Quaternion[] starts =
        {
            Quaternion.Identity,
            Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 2.1f),
            Quaternion.CreateFromAxisAngle(new Vector3(1, 0, 0), 1.4f),
        };
        foreach (Quaternion start in starts)
        {
            Quaternion level = LevelRoute.Level(start, Bottom, Front, down, goal);
            Assert.Near(1, Vector3.Dot(Vector3.Transform(Bottom, level), down), "drills down");
            Vector3 wanted = Vector3.Normalize(LevelRoute.Across(goal, -down));
            Assert.Near(1, Vector3.Dot(Vector3.Transform(Front, level), wanted), "cockpit to the goal");
        }
    }

    public static void AnUpsideDownShipComesLevelToo()
    {
        Quaternion over = Quaternion.CreateFromAxisAngle(new Vector3(0, 0, 1), (float)Math.PI);
        Quaternion level = LevelRoute.Level(over, Bottom, Front, Bottom, Vector3.Zero);
        Assert.Near(1, Vector3.Dot(Vector3.Transform(Bottom, level), Bottom), "drills down");
        Assert.Near(1, Vector3.Dot(Vector3.Transform(Front, level), Front), "rolled, the yaw stays");
    }

    public static void WithoutALevelHeadingTheYawStays()
    {
        Quaternion turned = Quaternion.CreateFromAxisAngle(new Vector3(0, 1, 0), 0.8f);
        Quaternion level = LevelRoute.Level(turned, Bottom, Front, Bottom, new Vector3(0, -50, 0));
        Assert.Near(1, Vector3.Dot(Vector3.Transform(Front, level), Vector3.Transform(Front, turned)), "yaw");
    }

    public static void TheDrillSettingIsKeptByGridName()
    {
        Config config = new();
        Assert.Equal(DrillSetting.Front, config.DrillsOf("[M1] one"), "unset");
        config.SetDrills("[M1] one", DrillSetting.Down);
        config.SetDrills("[M1] one", DrillSetting.Down);
        Assert.Equal(1, config.DrillsDownMiners.Count, "once");

        XmlSerializer serializer = new(typeof(Config));
        using StringWriter writer = new();
        serializer.Serialize(writer, config);
        using StringReader reader = new(writer.ToString());
        Config read = (Config)serializer.Deserialize(reader);
        Assert.Equal(DrillSetting.Down, read!.DrillsOf("[M1] one"), "read back");
        Assert.Equal(DrillSetting.Front, read.DrillsOf("[M2] two"), "another miner");
        read.SetDrills("[M1] one", DrillSetting.Front);
        Assert.Equal(0, read.DrillsDownMiners.Count, "set back");
    }
}
