using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ClientPlugin.Flight;

/// <summary>
/// LwAutoMiner-saved-flights.json in the plugin's data folder, apart from the world save. A file that cannot be read is
/// left as it is and nothing is written over it. No failure here may stop a flight.
/// </summary>
internal static class FlightSaveStore
{
    private static string path, livePath;

    /// <summary>The newest live records kept per miner: about two minutes.</summary>
    private const int LiveKept = 40;
    private static List<SavedFlight> live = new();

    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        path = Path.Combine(dataDir, "LwAutoMiner-saved-flights.json");
        livePath = Path.Combine(dataDir, "LwAutoMiner-live-flights.json");
        live = ReadLive();
        foreach (SavedFlight flight in Read()) HomeIds.Know(flight.MotherId);
    }

    /// <summary>
    /// A record every few seconds while a miner flies (4 Dec: a save made when the game closed had no record, and the
    /// miner was 43 m from the nearest one). Kept apart from the world-save records; a flight that ends clears its own.
    /// </summary>
    public static void AddLive(SavedFlight flight)
    {
        if (livePath == null) return;
        live = SaveFormat.AddLive(live, flight, LiveKept);
        HomeIds.Know(flight.MotherId);
        WriteLive();
    }

    public static void ClearLive(string minerTag, string motherName)
    {
        if (livePath == null || !live.Any(f => f.MinerTag == minerTag && f.MotherName == motherName)) return;
        live = live.Where(f => f.MinerTag != minerTag || f.MotherName != motherName).ToList();
        WriteLive();
    }

    private static void WriteLive()
    {
        try
        {
            string temporary = livePath + ".tmp";
            File.WriteAllText(temporary, SaveFormat.Write(live));
            File.Move(temporary, livePath, overwrite: true);
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SAVE live records could not be written: {e.Message}");
        }
    }

    private static List<SavedFlight> ReadLive()
    {
        try
        {
            if (File.Exists(livePath) && SaveFormat.TryRead(File.ReadAllText(livePath), out List<SavedFlight> flights, out _))
                return flights;
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SAVE live records could not be read: {e.Message}");
        }
        return new List<SavedFlight>();
    }

    /// <summary>All records; empty when there are none or the file cannot be read.</summary>
    public static IReadOnlyList<SavedFlight> Read() =>
        (TryRead(out List<SavedFlight> flights) ? flights : new List<SavedFlight>()).Concat(live).ToList();

    /// <summary>A record was written to the file: the world's loaded records take it too (4 Dec: after a miner's first
    /// flight of the session no record was left, so going home by itself and the Dock button found nothing).</summary>
    public static event Action<SavedFlight> Written;

    public static void Add(SavedFlight flight)
    {
        if (path == null)
        {
            FlightLog.Warn($"{flight.MinerTag} SAVE not written: no data folder");
            return;
        }
        try
        {
            if (!TryRead(out List<SavedFlight> flights)) return;
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, SaveFormat.Write(SaveFormat.Add(flights, flight)));
            File.Move(temporary, path, overwrite: true); // the old file stays whole if the writing fails
            HomeIds.Know(flight.MotherId);
            Written?.Invoke(flight);
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{flight.MinerTag} SAVE could not be written: {e}");
        }
    }

    private static bool TryRead(out List<SavedFlight> flights)
    {
        flights = new List<SavedFlight>();
        if (path == null) return false;
        try
        {
            if (!File.Exists(path)) return true;
            if (SaveFormat.TryRead(File.ReadAllText(path), out flights, out string problem)) return true;
            FlightLog.Warn($"SAVE file '{path}' is not used and not changed: {problem}");
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SAVE file '{path}' could not be read: {e}");
        }
        return false;
    }
}
