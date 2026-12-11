using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

/// <summary>The flight records of a world: written with the world save, an older save clears them (Lone 11 Dec).</summary>
public static class WorldFlightsTests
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

    private static string WorldFile(string folder, string id) => Path.Combine(folder, "Worlds", id + ".flights.json");

    private const long Minute = TimeSpan.TicksPerMinute;

    public static void RecordsAreWrittenWithTheWorldSaveAndReadBack()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string file = WorldFile(folder, "w1");
            FlightSaveStore.Attach(file, 100 * Minute);
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            FlightSaveStore.Add(SaveTests.Make(FlightState.DrillCollect, tag: "[M2]", drill: true));
            Assert.True(!File.Exists(file), "nothing is written before the game saves the world");
            FlightSaveStore.WorldSaving(file, 120 * Minute);
            Assert.True(File.Exists(file), "written with the world save");
            Assert.True(!File.Exists(file + ".tmp"), "no temporary file left");
            Assert.True(SaveFormat.TryReadWorld(File.ReadAllText(file), out WorldRecords written, out _), "readable");
            Assert.Equal(2, written.Flights.Count, "two records in the file");
            Assert.Equal(120 * Minute, written.SavedAtTicks, "the game time of the save");

            FlightSaveStore.Attach(file, 120 * Minute); // the same world again
            IReadOnlyList<SavedFlight> read = FlightSaveStore.Read();
            Assert.Equal(2, read.Count, "both came back");
            Assert.True(read.Any(f => f.MinerTag == "[M2]" && f.Drill != null), "the drill data too");
        }
        finally { Delete(folder); }
    }

    public static void AnOlderSaveKeepsOnlyTheDockAndTheHome()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string file = WorldFile(folder, "w1");
            FlightSaveStore.Attach(file, 0);
            SavedFlight first = SaveTests.Make(FlightState.DrillCollect, x: 1, drill: true);
            SavedFlight second = SaveTests.Make(FlightState.ReturnToStart, x: 2, drill: true) with
            {
                Way = new List<SavedVector> { new(1, 2, 3), new(4, 5, 6) }
            };
            FlightSaveStore.Add(first);
            FlightSaveStore.Add(second);
            FlightSaveStore.Add(SaveTests.Make(FlightState.Turn, tag: "[M2]"));
            FlightSaveStore.WorldSaving(file, 600 * Minute);

            FlightSaveStore.Attach(file, 60 * Minute); // an older save of the same world
            IReadOnlyList<SavedFlight> read = FlightSaveStore.Read();
            Assert.Equal(2, read.Count, "the newest record of each miner");
            SavedFlight m1 = read.First(f => f.MinerTag == "[M1]");
            Assert.Equal(FlightState.FindWayHome, m1.State, "goes home from where it is");
            Assert.True(m1.Drill == null, "no drill data of the other run");
            Assert.True(m1.Way == null, "no way of the other run");
            Assert.True(m1.Dock != null && m1.MotherName != null, "the dock and the home stay");
            Assert.Equal(second.Ship, m1.Ship, "the newest one");
        }
        finally { Delete(folder); }
    }

    public static void OnlyAWorldMoreThanAMinuteBehindItsFileIsOlder()
    {
        Assert.True(SaveFormat.IsOlderSave(100 * Minute, 98 * Minute), "two minutes behind");
        Assert.False(SaveFormat.IsOlderSave(100 * Minute, 100 * Minute - Minute / 2), "half a minute: a save in between");
        Assert.False(SaveFormat.IsOlderSave(100 * Minute, 130 * Minute), "ahead of the file");
        Assert.False(SaveFormat.IsOlderSave(0, 50 * Minute), "the file has no time");
        Assert.False(SaveFormat.IsOlderSave(100 * Minute, 0), "the world has no time");
    }

    public static void TwoWorldsKeepTheirOwnRecords()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string a = WorldFile(folder, "a"), b = WorldFile(folder, "b");
            FlightSaveStore.Attach(a, 10 * Minute);
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            FlightSaveStore.WorldSaving(a, 10 * Minute);
            FlightSaveStore.Attach(b, 10 * Minute);
            Assert.Equal(0, FlightSaveStore.Read().Count, "the other world has none");
            FlightSaveStore.Attach(a, 10 * Minute);
            Assert.Equal(1, FlightSaveStore.Read().Count, "and the first has its own");
            FlightSaveStore.Detach();
            Assert.Equal(0, FlightSaveStore.Read().Count, "a world that is left keeps nothing");
        }
        finally { Delete(folder); }
    }

    public static void ASavedWorldWithoutAnIdKeepsItsRecordsInMemory()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            FlightSaveStore.Attach(null, 0);
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            FlightSaveStore.WorldSaving(null, 5 * Minute); // no file name: nothing to write, no failure
            Assert.Equal(1, FlightSaveStore.Read().Count, "still there");
            Assert.True(!Directory.Exists(Path.Combine(folder, "Worlds")), "no file made");
        }
        finally { Delete(folder); }
    }

    public static void ABrokenWorldFileIsNotUsedAndNotOverwritten()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string file = WorldFile(folder, "w1");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "{ this is not json");
            FlightSaveStore.Attach(file, 0);
            Assert.Equal(0, FlightSaveStore.Read().Count, "nothing read");
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            FlightSaveStore.WorldSaving(file, 5 * Minute);
            Assert.Equal("{ this is not json", File.ReadAllText(file), "the unreadable file is left as it is");
        }
        finally { Delete(folder); }
    }

    public static void AFileFromANewerFormatIsNotOverwritten()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string file = WorldFile(folder, "w1");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string newer = "{\"Version\": 99, \"Flights\": []}";
            File.WriteAllText(file, newer);
            FlightSaveStore.Attach(file, 0);
            FlightSaveStore.Add(SaveTests.Make(FlightState.FlyHome));
            FlightSaveStore.WorldSaving(file, 5 * Minute);
            Assert.Equal(newer, File.ReadAllText(file), "kept for the newer plugin");
        }
        finally { Delete(folder); }
    }

    public static void LiveRecordsAreWrittenWithTheWorldAndClearedWhenTheFlightEnds()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string file = WorldFile(folder, "w1");
            FlightSaveStore.Attach(file, 0);
            SavedFlight live = SaveTests.Make(FlightState.FlyHome);
            FlightSaveStore.AddLive(live);
            Assert.Equal(1, FlightSaveStore.Read().Count, "the live record is found");
            FlightSaveStore.WorldSaving(file, 5 * Minute);
            FlightSaveStore.Attach(file, 5 * Minute);
            Assert.Equal(1, FlightSaveStore.Read().Count, "and it comes back with the world");
            FlightSaveStore.ClearLive(live.MinerTag, live.MotherName);
            Assert.Equal(0, FlightSaveStore.Read().Count, "gone when the flight ends");
        }
        finally { Delete(folder); }
    }

    public static void TheFirstWorldTakesTheOldRecordsOfAllWorldsOnce()
    {
        string folder = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(folder, "LwAutoMiner-saved-flights.json"),
                SaveFormat.Write(new[] { SaveTests.Make(FlightState.FlyHome), SaveTests.Make(FlightState.Turn, tag: "[M2]") }));
            FlightSaveStore.Open(folder);
            string first = WorldFile(folder, "a"), second = WorldFile(folder, "b");
            FlightSaveStore.Attach(first, 50 * Minute);
            Assert.Equal(2, FlightSaveStore.Read().Count, "taken");
            Assert.True(File.Exists(first), "the world has its file at once (exit without saving keeps them)");
            FlightSaveStore.Attach(second, 50 * Minute);
            Assert.Equal(0, FlightSaveStore.Read().Count, "another world takes nothing");
            FlightSaveStore.Attach(first, 50 * Minute);
            Assert.Equal(2, FlightSaveStore.Read().Count, "the first one keeps them");
        }
        finally { Delete(folder); }
    }

    public static void ANewInstallTakesNothingAndWritesNothingBeforeTheFirstSave()
    {
        string folder = NewFolder();
        try
        {
            FlightSaveStore.Open(folder);
            string file = WorldFile(folder, "w1");
            FlightSaveStore.Attach(file, 0);
            Assert.Equal(0, FlightSaveStore.Read().Count, "no records");
            Assert.True(!File.Exists(file), "no file");
            Assert.True(!File.Exists(Path.Combine(folder, "LwAutoMiner-flights-adopted")), "no marker for nothing");
        }
        finally { Delete(folder); }
    }
}
