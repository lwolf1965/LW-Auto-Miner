using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ClientPlugin.Flight;

/// <summary>
/// The records of the flights of the world that is loaded (Lone 11 Dec: they belong to the world, as the miner settings
/// do). They are kept in memory and written to <c>Worlds\&lt;save id&gt;.flights.json</c> when the game saves the world, so
/// the file always belongs to the save the world goes back to (after "exit without saving" or a crash the records are
/// those of the last save, not of a run the world never saw). The file also holds the world's game time at the save: a
/// world that is older than its file is an older save, and then only the dock and the home of each miner are kept
/// (<see cref="SaveFormat.Cleared"/>), so a miner outside goes home from where it is. A world without a file takes the
/// records of the old file of all worlds once (<c>LwAutoMiner-saved-flights.json</c>, not written any more). A file that
/// cannot be read is left as it is and nothing is written over it. No failure here may stop a flight.
/// </summary>
internal static class FlightSaveStore
{
    private static readonly object Gate = new();

    /// <summary>The newest live records kept per miner: about two minutes.</summary>
    private const int LiveKept = 40;

    private static string legacyPath, legacyLivePath, adoptedFlag;
    private static string worldPath;
    private static bool worldFileUnreadable;
    private static List<SavedFlight> records = new();
    private static List<SavedFlight> live = new();

    /// <summary>A record was added: the world's loaded records take it too (4 Dec: after a miner's first flight of the
    /// session no record was left, so going home by itself and the Dock button found nothing).</summary>
    public static event Action<SavedFlight> Written;

    /// <summary>The plugin's data folder: where the old files of all worlds are, for the one-time take-over.</summary>
    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        lock (Gate)
        {
            legacyPath = Path.Combine(dataDir, "LwAutoMiner-saved-flights.json");
            legacyLivePath = Path.Combine(dataDir, "LwAutoMiner-live-flights.json");
            adoptedFlag = Path.Combine(dataDir, "LwAutoMiner-flights-adopted");
        }
    }

    /// <summary>
    /// A world was loaded: its records are read from <paramref name="path"/> (null: the world has no save id yet, so the
    /// records stay in memory until its first save). <paramref name="worldTicks"/>: the world's game time, 0 = unknown.
    /// Returns what was found, for the log.
    /// </summary>
    public static string Attach(string path, long worldTicks)
    {
        lock (Gate)
        {
            worldPath = path;
            worldFileUnreadable = false;
            records = new List<SavedFlight>();
            live = new List<SavedFlight>();
            string found = path == null ? "this world has no save id yet; its records are written from its first save on"
                : File.Exists(path) ? ReadWorldFile(path, worldTicks)
                : TakeOverOldFiles(path) ?? "new world file, no records";
            foreach (SavedFlight flight in records.Concat(live)) Know(flight);
            return found;
        }
    }

    /// <summary>The world was left or closed: its records are not kept.</summary>
    public static void Detach()
    {
        lock (Gate)
        {
            worldPath = null;
            worldFileUnreadable = false;
            records = new List<SavedFlight>();
            live = new List<SavedFlight>();
        }
    }

    private static string ReadWorldFile(string path, long worldTicks)
    {
        try
        {
            if (!SaveFormat.TryReadWorld(File.ReadAllText(path), out WorldRecords world, out string problem))
            {
                worldFileUnreadable = true;
                FlightLog.Warn($"SAVE file '{path}' is not used and not changed: {problem}");
                return "file not used (not readable)";
            }
            if (SaveFormat.IsOlderSave(world.SavedAtTicks, worldTicks))
            {
                records = SaveFormat.Cleared(world.Flights.Concat(world.Live));
                TimeSpan older = TimeSpan.FromTicks(world.SavedAtTicks - worldTicks);
                return $"this is an older save than its file ({(int)older.TotalHours} h {older.Minutes} min of game time): " +
                       $"{world.Flights.Count + world.Live.Count} records cut to {records.Count}, way and drill data dropped";
            }
            records = world.Flights;
            live = world.Live;
            return $"{records.Count} records, {live.Count} live";
        }
        catch (Exception e)
        {
            worldFileUnreadable = true;
            FlightLog.Warn($"SAVE file '{path}' could not be read: {e}");
            return "file not used (could not be read)";
        }
    }

    /// <summary>
    /// The first world without a file takes the records of all worlds once and gets its file at once, so that "exit
    /// without saving" does not lose them. Null: nothing taken.
    /// </summary>
    private static string TakeOverOldFiles(string path)
    {
        if (legacyPath == null || adoptedFlag == null || File.Exists(adoptedFlag)) return null;
        if (!File.Exists(legacyPath) && !File.Exists(legacyLivePath)) return null; // a new install has nothing to take
        try
        {
            records = ReadOld(legacyPath).Concat(ReadOld(legacyLivePath)).ToList();
            File.WriteAllText(adoptedFlag, "The first world after the update took the flight records of all worlds.");
            WriteWorldFile(path, 0);
            return $"first world file: {records.Count} records of the old file of all worlds taken";
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SAVE the old records could not be taken: {e.Message}");
            return null;
        }
    }

    private static List<SavedFlight> ReadOld(string path)
    {
        try
        {
            if (path != null && File.Exists(path) && SaveFormat.TryRead(File.ReadAllText(path), out List<SavedFlight> flights, out _))
                return flights;
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SAVE '{path}' could not be read: {e.Message}");
        }
        return new List<SavedFlight>();
    }

    /// <summary>
    /// The game saves the world (any thread): the records go to its file. A world without a save id writes nothing; a file
    /// that could not be read is not written over. Never throws.
    /// </summary>
    public static void WorldSaving(string path, long worldTicks)
    {
        if (path == null) return;
        lock (Gate)
        {
            try
            {
                if (path != worldPath)
                {
                    worldPath = path; // Save as: the new save id has its own file
                    worldFileUnreadable = false;
                }
                if (worldFileUnreadable) return;
                WriteWorldFile(path, worldTicks);
                FlightLog.Info($"SAVE {records.Count} records, {live.Count} live written with the world save ({Path.GetFileName(path)})");
            }
            catch (Exception e)
            {
                FlightLog.Warn($"SAVE the world's records could not be written: {e.Message}");
            }
        }
    }

    private static void WriteWorldFile(string path, long worldTicks)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, SaveFormat.WriteWorld(records, live, worldTicks));
        File.Move(temporary, path, overwrite: true); // the old file stays whole if the writing fails
    }

    /// <summary>
    /// A record every few seconds while a miner flies (4 Dec: a save made when the game closed had no record, and the
    /// miner was 43 m from the nearest one). Kept apart from the others; a flight that ends clears its own.
    /// </summary>
    public static void AddLive(SavedFlight flight)
    {
        lock (Gate)
        {
            live = SaveFormat.AddLive(live, flight, LiveKept);
            Know(flight);
        }
    }

    public static void ClearLive(string minerTag, string motherName)
    {
        lock (Gate)
            live = live.Where(f => f.MinerTag != minerTag || f.MotherName != motherName).ToList();
    }

    /// <summary>All records of this world, the live ones too.</summary>
    public static IReadOnlyList<SavedFlight> Read()
    {
        lock (Gate) return records.Concat(live).ToList();
    }

    public static void Add(SavedFlight flight)
    {
        lock (Gate)
        {
            records = SaveFormat.Add(records, flight);
            Know(flight);
        }
        Written?.Invoke(flight);
    }

    private static void Know(SavedFlight flight)
    {
        HomeIds.Know(flight.MotherId);
        HomeIds.KnowName(flight.MotherName);
    }
}
