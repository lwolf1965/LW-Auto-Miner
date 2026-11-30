using System;
using System.Collections.Generic;
using System.IO;

namespace ClientPlugin.Flight;

/// <summary>
/// LwAutoMiner-saved-flights.json in the plugin's data folder, apart from the world save. A file that cannot be read is
/// left as it is and nothing is written over it. No failure here may stop a flight.
/// </summary>
internal static class FlightSaveStore
{
    private static string path;

    public static void Open(string dataDir)
    {
        if (!string.IsNullOrEmpty(dataDir)) path = Path.Combine(dataDir, "LwAutoMiner-saved-flights.json");
    }

    /// <summary>All records; empty when there are none or the file cannot be read.</summary>
    public static IReadOnlyList<SavedFlight> Read() => TryRead(out List<SavedFlight> flights) ? flights : new List<SavedFlight>();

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
