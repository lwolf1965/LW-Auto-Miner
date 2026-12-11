using System.IO;
using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

/// <summary>The setup of a miner: defaults, the plugin spacing as fallback, and the file.</summary>
public static class MinerSettingsTests
{
    public static void ANewMinerHasTheDefaultsAndFollowsThePluginSpacing()
    {
        MinerSettings.Reset();
        Assert.True(MinerSettings.Of("[M1]#1") == MinerSetup.Default, "defaults");
        Assert.Equal(90, MinerSettings.Spacing("[M1]#1", 90), "plugin spacing");
        Assert.Equal(70, MinerSettings.Spacing("[M1]#1", 70), "follows a changed plugin setting");
    }

    public static void AMinerWithItsOwnSpacingKeepsIt()
    {
        MinerSettings.Reset();
        Assert.True(MinerSettings.Set("[M1]#1", new MinerSetup(DrillSetting.Down, 60)), "set");
        Assert.Equal(60, MinerSettings.Spacing("[M1]#1", 90), "own spacing");
        Assert.True(MinerSettings.Of("[M1]#1").Drills == DrillSetting.Down, "drills");
        Assert.Equal(90, MinerSettings.Spacing("[M2]#1", 90), "another miner is not touched");
        Assert.True(!MinerSettings.Set("[M1]#1", new MinerSetup(DrillSetting.Down, 60)), "same again changes nothing");
    }

    public static void BackToTheDefaultsRemovesTheEntryAndTheFileKeepsTheRest()
    {
        string dir = Path.Combine(Path.GetTempPath(), "lwam-" + System.Guid.NewGuid());
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "world.settings.json");
        MinerSettings.Reset();
        MinerSettings.Begin(file, adoptOld: false);
        MinerSettings.Set("[M1]#1", new MinerSetup(DrillSetting.Down, 55));
        MinerSettings.Set("[M2]#1", new MinerSetup(DrillSetting.Front, 80));
        MinerSettings.Set("[M2]#1", MinerSetup.Default);
        MinerSettings.SaveTo(file);
        MinerSettings.Reset();
        MinerSettings.Begin(file, adoptOld: false);
        Assert.Equal(55, MinerSettings.Spacing("[M1]#1", 90), "saved and read back");
        Assert.True(MinerSettings.Of("[M1]#1").Drills == DrillSetting.Down, "drills read back");
        Assert.True(MinerSettings.Of("[M2]#1") == MinerSetup.Default, "defaults removed");
        MinerSettings.Reset();
        Directory.Delete(dir, true);
    }

    public static void ASpacingOutsideTheRangeIsPulledIn()
    {
        MinerSettings.Reset();
        MinerSettings.Set("[M1]#1", new MinerSetup(DrillSetting.Front, 10));
        Assert.Equal(LineSettings.SpacingLow, MinerSettings.Spacing("[M1]#1", 90), "low end");
        MinerSettings.Reset();
    }
}
