using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ClientPlugin.Flight;

/// <summary>
/// What the player set for one miner in its own dialog: which way the drills look, and the line spacing (null: the
/// plugin setting is used). A miner never set has the defaults.
/// </summary>
internal sealed record MinerSetup(DrillSetting Drills, int? SpacingPercent)
{
    public static readonly MinerSetup Default = new(DrillSetting.Front, null);
}

/// <summary>
/// The setups of all miners, by the miner's grid name (as the drills side was kept before). Saved in
/// LwAutoMiner-miner-settings.json in the plugin's data folder, apart from the world save, like the saved flights; a
/// file that cannot be read is left as it is.
/// </summary>
internal static class MinerSettings
{
    private sealed class Entry
    {
        public string Drills { get; set; } = nameof(DrillSetting.Front);
        public int? Spacing { get; set; }
    }

    private static Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private static string path;
    private static readonly object Gate = new(); // the dialog reads on the UI thread, the commands write on the server thread

    /// <summary>Where a file problem is reported (the plugin sets the log).</summary>
    public static Action<string> OnProblem = _ => { };

    public static MinerSetup Of(string minerKey)
    {
        Entry e;
        lock (Gate)
            if (minerKey == null || !entries.TryGetValue(minerKey, out e)) return MinerSetup.Default;
        DrillSetting drills = Enum.TryParse(e.Drills, out DrillSetting parsed) ? parsed : DrillSetting.Front;
        return new MinerSetup(drills, e.Spacing is { } s ? LineSettings.SpacingInRange(s) : null);
    }

    /// <summary>The spacing this miner flies with: its own, or the plugin setting.</summary>
    public static int Spacing(string minerKey, int pluginPercent) => Of(minerKey).SpacingPercent ?? pluginPercent;

    /// <summary>Apply: false when nothing changed.</summary>
    public static bool Set(string minerKey, MinerSetup setup)
    {
        if (string.IsNullOrEmpty(minerKey) || setup == null || setup == Of(minerKey)) return false;
        lock (Gate)
        {
            if (setup == MinerSetup.Default) entries.Remove(minerKey);
            else entries[minerKey] = new Entry
            {
                Drills = setup.Drills.ToString(),
                Spacing = setup.SpacingPercent is { } s ? LineSettings.SpacingInRange(s) : null
            };
            Save();
        }
        return true;
    }

    /// <summary>
    /// Brings the drills choices of older versions over (the grid names set to "down"): never over a setup the player
    /// already made.
    /// </summary>
    public static void TakeOver(IEnumerable<string> downMiners)
    {
        bool any = false;
        foreach (string name in downMiners ?? [])
        {
            if (string.IsNullOrEmpty(name) || entries.ContainsKey(name)) continue;
            entries[name] = new Entry { Drills = nameof(DrillSetting.Down) };
            any = true;
        }
        if (any) Save();
    }

    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        path = Path.Combine(dataDir, "LwAutoMiner-miner-settings.json");
        try
        {
            if (File.Exists(path))
                entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception e)
        {
            OnProblem?.Invoke($"MINERSETTINGS file could not be read: {e.Message}");
            path = null;
        }
    }

    public static void Reset() { entries = new(StringComparer.Ordinal); path = null; }

    private static void Save()
    {
        if (path == null) return;
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e)
        {
            OnProblem?.Invoke($"MINERSETTINGS file could not be written: {e.Message}");
        }
    }
}
