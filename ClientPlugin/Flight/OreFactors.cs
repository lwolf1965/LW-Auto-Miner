using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ClientPlugin.Flight;

/// <summary>
/// Kilograms of ore gained per ore cell mined, learned from the trips the miners fly. The key is the ore and the
/// DRILL SET (the drills by name and number, in any combination), never the miner's type or name: any miner with the
/// same drills gets the same figure. Where nothing is learned the vanilla table in <see cref="OreAmount"/> is used.
/// Saved in LwAutoMiner-ore-factors.json; a file that cannot be read is left as it is.
/// </summary>
internal static class OreFactors
{
    /// <summary>A trip that took fewer cells away says too little.</summary>
    public const int MinCells = 100;

    private sealed class Sum
    {
        public double Kg { get; set; }
        public double Cells { get; set; }
    }

    private static Dictionary<string, Sum> sums = new(StringComparer.Ordinal);
    private static string path;

    /// <summary>Where a file problem is reported (the plugin sets the log).</summary>
    public static Action<string> OnProblem = null;

    /// <summary>The drills as "Drill 3.5 m x1 + Drill 5.25 m x4": sorted, so the order of the blocks does not matter.</summary>
    public static string Key(string drillNames) => string.Join(" + ",
        (drillNames ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .OrderBy(n => n, StringComparer.Ordinal));

    private static string Id(string ore, string drillSet) => $"{ore}|{Key(drillSet)}";

    /// <summary>The learned kg per cell for this ore with these drills, or null.</summary>
    public static double? Per(string ore, string drillSet)
    {
        if (string.IsNullOrEmpty(drillSet)) return null;
        return sums.TryGetValue(Id(ore, drillSet), out Sum s) && s.Cells >= MinCells ? s.Kg / s.Cells : null;
    }

    /// <summary>Adds a trip: false when it is not worth learning from.</summary>
    public static bool Learn(string ore, string drillSet, int cellsGone, double gainKg)
    {
        if (string.IsNullOrEmpty(ore) || string.IsNullOrEmpty(drillSet) || cellsGone < MinCells || gainKg <= 0) return false;
        string id = Id(ore, drillSet);
        if (!sums.TryGetValue(id, out Sum s)) sums[id] = s = new Sum();
        s.Kg += gainKg;
        s.Cells += cellsGone;
        Save();
        return true;
    }

    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        path = Path.Combine(dataDir, "LwAutoMiner-ore-factors.json");
        try
        {
            if (File.Exists(path))
                sums = JsonSerializer.Deserialize<Dictionary<string, Sum>>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception e)
        {
            OnProblem?.Invoke($"OREFACTORS file could not be read: {e.Message}");
            path = null;
        }
    }

    public static void Reset() { sums = new(StringComparer.Ordinal); path = null; }

    private static void Save()
    {
        if (path == null) return;
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(sums, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e)
        {
            OnProblem?.Invoke($"OREFACTORS file could not be written: {e.Message}");
        }
    }
}
