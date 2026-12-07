using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClientPlugin;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using ClientPlugin.Settings;

namespace LwAutoMiner.Tests;

/// <summary>The files in the plugin's data folder: Config.xml, the saved flights and the log files.</summary>
public static class StorageTests
{
    private static string NewFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "LwAutoMinerTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void Delete(string folder)
    {
        try { Directory.Delete(folder, recursive: true); }
        catch (IOException) { }
    }

    public static void NoSettingsFileGivesTheDefaultsAndWritesOne()
    {
        string folder = NewFolder();
        try
        {
            Config config = ConfigStorage.Load(folder);
            Assert.Equal(30, config.MinLineCells, "cells");
            Assert.True(!config.Diagnostics, "developer tools off");
            Assert.True(File.Exists(Path.Combine(folder, "Config.xml")), "file written so that it can be edited");
        }
        finally { Delete(folder); }
    }

    public static void NoFolderGivesTheDefaultsAndWritesNothing()
    {
        Assert.Equal(30, ConfigStorage.Load(null).MinLineCells, "null");
        Assert.Equal(30, ConfigStorage.Load("").MinLineCells, "empty");
    }

    public static void SettingsComeBackAsTheyWereSaved()
    {
        string folder = NewFolder();
        try
        {
            Config config = ConfigStorage.Load(folder);
            config.MinLineCells = 77;
            config.LineSpacingPercent = 60;
            config.Diagnostics = true;
            config.SetDrills("Miner [M2]", DrillSetting.Down);
            ConfigStorage.Save(config);

            Config read = ConfigStorage.Load(folder);
            Assert.Equal(77, read.MinLineCells, "cells");
            Assert.Equal(60, read.LineSpacingPercent, "spacing");
            Assert.True(read.Diagnostics, "diagnostics");
            Assert.True(read.DrillsOf("Miner [M2]") == DrillSetting.Down, "drills down by grid name");
            Assert.True(read.DrillsOf("Miner [M3]") == DrillSetting.Front, "others front");
        }
        finally { Delete(folder); }
    }

    public static void ABrokenSettingsFileGivesTheDefaultsAndStaysAsItIs()
    {
        string folder = NewFolder();
        try
        {
            string path = Path.Combine(folder, "Config.xml");
            File.WriteAllText(path, "<Config><MinLineCells>not a number");
            Config config = ConfigStorage.Load(folder);
            Assert.Equal(30, config.MinLineCells, "defaults");
            Assert.Equal("<Config><MinLineCells>not a number", File.ReadAllText(path), "the player's file is not overwritten");
        }
        finally { Delete(folder); }
    }

    public static void OutOfRangeSettingsInTheFileAreKeptInRange()
    {
        string folder = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(folder, "Config.xml"),
                "<Config><MinLineCells>100000</MinLineCells><LineSpacingPercent>5</LineSpacingPercent></Config>");
            Config config = ConfigStorage.Load(folder);
            Assert.Equal(500, config.MinLineCells, "cells top");
            Assert.Equal(50, config.LineSpacingPercent, "spacing bottom");
        }
        finally { Delete(folder); }
    }

    public static void SavedFlightsAreWrittenAndReadBack()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            FlightSaveStore.Add(SaveTests.Make(FlightState.DrillCollect, tag: "[M2]", drill: true));
            IReadOnlyList<SavedFlight> read = FlightSaveStore.Read();
            Assert.Equal(2, read.Count, "two records");
            Assert.True(read.Any(f => f.MinerTag == "[M2]" && f.Drill != null), "drill record");
            Assert.True(!File.Exists(Path.Combine(folder, "LwAutoMiner-saved-flights.json.tmp")), "no temporary file left");
        }
        finally { Delete(folder); }
    }

    public static void ABrokenSavedFlightsFileIsNotUsedAndNotOverwritten()
    {
        string folder = NewFolder();
        try
        {
            string path = Path.Combine(folder, "LwAutoMiner-saved-flights.json");
            File.WriteAllText(path, "{ this is not json");
            FlightSaveStore.Open(folder);
            Assert.Equal(0, FlightSaveStore.Read().Count, "nothing read");
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            Assert.Equal("{ this is not json", File.ReadAllText(path), "the unreadable file is left as it is");
        }
        finally { Delete(folder); }
    }

    public static void AFileFromANewerFormatIsNotOverwritten()
    {
        string folder = NewFolder();
        try
        {
            string path = Path.Combine(folder, "LwAutoMiner-saved-flights.json");
            string newer = "{\"Version\": 99, \"Flights\": []}";
            File.WriteAllText(path, newer);
            FlightSaveStore.Open(folder);
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            Assert.Equal(newer, File.ReadAllText(path), "kept for the newer plugin");
        }
        finally { Delete(folder); }
    }

    public static void LiveRecordsAreKeptApartAndClearedWhenTheFlightEnds()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            SavedFlight live = SaveTests.Make(FlightState.FlyHome);
            FlightSaveStore.AddLive(live);
            Assert.Equal(1, FlightSaveStore.Read().Count, "live record is found");
            FlightSaveStore.Open(folder); // a new game start reads the file again
            Assert.Equal(1, FlightSaveStore.Read().Count, "and it survives a restart");
            FlightSaveStore.ClearLive(live.MinerTag, live.MotherName);
            Assert.Equal(0, FlightSaveStore.Read().Count, "gone when the flight ends");
        }
        finally { Delete(folder); }
    }

    public static void TheFlightLogStartsANewFileAtTheCapAndKeepsTheOldOne()
    {
        string folder = NewFolder();
        long cap = FlightLog.MaxCharacters;
        try
        {
            FlightLog.MaxCharacters = 2000;
            FlightLog.Open(folder);
            for (int i = 0; i < 60; i++) FlightLog.Sample("line " + i + " " + new string('x', 50));
            FlightLog.Close();
            string current = Path.Combine(folder, "LwAutoMiner-flight.log");
            string previous = Path.Combine(folder, "LwAutoMiner-flight.previous.log");
            Assert.True(File.Exists(previous), "the old file is kept");
            Assert.True(File.ReadAllText(previous).Length > 2000, "it holds what was over the cap");
            Assert.True(File.ReadAllText(current).Length < 2000, "the new file is small again");
            Assert.True(File.ReadAllText(current).Contains("line 59"), "the newest lines are in the new file");
        }
        finally
        {
            FlightLog.Close();
            FlightLog.MaxCharacters = cap;
            Delete(folder);
        }
    }

    public static void TheProbeLogStartsANewFileAtTheCapAndKeepsTheOldOne()
    {
        string folder = NewFolder();
        long cap = ProbeLog.MaxCharacters;
        try
        {
            ProbeLog.MaxCharacters = 2000;
            ProbeLog.Open(folder);
            for (int i = 0; i < 60; i++) ProbeLog.Info("line " + i + " " + new string('x', 50));
            ProbeLog.Close();
            string current = Path.Combine(folder, "LwAutoMiner-probe.log");
            string previous = Path.Combine(folder, "LwAutoMiner-probe.previous.log");
            Assert.True(File.Exists(previous), "the old file is kept");
            Assert.True(File.ReadAllText(current).Length < 2000, "the new file is small again");
            Assert.True(File.ReadAllText(current).Contains("line 59"), "the newest lines are in the new file");
        }
        finally
        {
            ProbeLog.Close();
            ProbeLog.MaxCharacters = cap;
            Delete(folder);
        }
    }
}
