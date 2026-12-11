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
/// A miner's home as the miner keeps it: the grid it parks on and the connector it parks with. Set by docking, never by
/// a flight (Lone 11 Dec). The grid id is new after every game start, so the grid name and the connector name find it again.
/// </summary>
internal sealed record MinerHome(string Grid, string Id, string Connector);

/// <summary>
/// The setups of the miners of the loaded world, by the miner's grid name, with the home of each miner. One file per
/// world, named by the world's save id, written when the game saves the world (Lone 11 Dec: not one file for all worlds);
/// a file that cannot be read is left as it is.
/// </summary>
internal static class MinerSettings
{
    private sealed class Entry
    {
        public string Drills { get; set; } = nameof(DrillSetting.Front);
        public int? Spacing { get; set; }
        public string HomeGrid { get; set; }
        public string HomeId { get; set; }
        public string HomeConnector { get; set; }
    }

    private static Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    /// <summary>The setups of all worlds of older versions; only the start of the first world that has no file.</summary>
    private static Dictionary<string, Entry> legacy = new(StringComparer.Ordinal);
    private static string path; // this world's file; null: the world has no save id yet, or its file could not be read
    private static bool dirty;
    private static bool loadedFailed;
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
            entries.TryGetValue(minerKey, out Entry old);
            Entry made = new()
            {
                Drills = setup.Drills.ToString(),
                Spacing = setup.SpacingPercent is { } s ? LineSettings.SpacingInRange(s) : null,
                HomeGrid = old?.HomeGrid,
                HomeId = old?.HomeId,
                HomeConnector = old?.HomeConnector
            };
            if (setup == MinerSetup.Default && made.HomeGrid == null) entries.Remove(minerKey);
            else entries[minerKey] = made;
            Save();
        }
        return true;
    }

    /// <summary>The home the miner parks on, or null when it never docked (and no record gave one).</summary>
    public static MinerHome HomeOf(string minerKey)
    {
        lock (Gate)
            return minerKey != null && entries.TryGetValue(minerKey, out Entry e) && e.HomeGrid != null
                ? new MinerHome(e.HomeGrid, e.HomeId, e.HomeConnector)
                : null;
    }

    /// <summary>
    /// Docking sets the home: another grid or connector replaces it. The same grid and connector with a new grid id (a
    /// game start) only updates the id.
    /// </summary>
    public static void SetHome(string minerKey, MinerHome home)
    {
        if (string.IsNullOrEmpty(minerKey) || home?.Grid == null) return;
        lock (Gate)
        {
            entries.TryGetValue(minerKey, out Entry e);
            if (e != null && e.HomeGrid == home.Grid && e.HomeId == home.Id && e.HomeConnector == home.Connector) return;
            e ??= entries[minerKey] = new Entry();
            e.HomeGrid = home.Grid;
            e.HomeId = home.Id;
            e.HomeConnector = home.Connector;
            HomeIds.KnowName(home.Grid);
            Save();
        }
    }

    /// <summary>
    /// Once, for miners that have no home in their config: the mother ship of their newest saved flight (the connector
    /// is not known then and docking fills it in). Never over a home the miner has.
    /// </summary>
    public static void TakeOverHomes(IEnumerable<(string Miner, string Grid, string Id)> newest)
    {
        bool any = false;
        lock (Gate)
            foreach ((string miner, string grid, string id) in newest ?? [])
            {
                if (string.IsNullOrEmpty(miner) || string.IsNullOrEmpty(grid)) continue;
                entries.TryGetValue(miner, out Entry e);
                if (e?.HomeGrid != null) continue;
                e ??= entries[miner] = new Entry();
                e.HomeGrid = grid;
                e.HomeId = id;
                HomeIds.KnowName(grid);
                any = true;
            }
        if (any) Save();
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

    /// <summary>
    /// The plugin's data folder: reads the old file of all worlds (before 0.1.2.0 final) as the start for the first world
    /// that has no file of its own. Nothing is written to it any more.
    /// </summary>
    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        try
        {
            string old = Path.Combine(dataDir, "LwAutoMiner-miner-settings.json");
            if (File.Exists(old))
                legacy = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(old)) ?? new();
        }
        catch (Exception e)
        {
            OnProblem?.Invoke($"MINERSETTINGS the old file could not be read: {e.Message}");
        }
    }

    /// <summary>
    /// A world was loaded: its setups come from its own file (named by the world's save id), else, when
    /// <paramref name="adoptOld"/>, from the old file of all worlds. A file that cannot be read is left as it is and
    /// nothing is written over it. <paramref name="worldFile"/> is null for a world without a save id yet.
    /// Returns true when the setups were taken from the old file (the caller adds the older sources).
    /// </summary>
    public static bool Begin(string worldFile, bool adoptOld)
    {
        bool adopted = false;
        lock (Gate)
        {
            entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
            path = worldFile;
            dirty = false;
            loadedFailed = false;
            HomeIds.ForgetNames();
            try
            {
                if (worldFile != null && File.Exists(worldFile))
                    entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(worldFile)) ??
                              new Dictionary<string, Entry>(StringComparer.Ordinal);
                else if (adoptOld)
                {
                    foreach (KeyValuePair<string, Entry> old in legacy) entries[old.Key] = old.Value;
                    dirty = adopted = true;
                }
            }
            catch (Exception e)
            {
                OnProblem?.Invoke($"MINERSETTINGS the world file could not be read: {e.Message}");
                path = null; // never write over a file that could not be read
                loadedFailed = true;
            }
            foreach (Entry e in entries.Values) HomeIds.KnowName(e.HomeGrid);
        }
        return adopted;
    }

    /// <summary>The world was left: its setups are not kept.</summary>
    public static void Detach()
    {
        lock (Gate)
        {
            entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
            path = null;
            dirty = false;
            loadedFailed = false;
        }
    }

    /// <summary>
    /// The game is saving the world with this file name (a world's first save, or Save as, gives a new one): the setups
    /// are written to it, so the file always belongs to the save the world goes back to.
    /// </summary>
    public static void SaveTo(string worldFile)
    {
        if (string.IsNullOrEmpty(worldFile)) return;
        lock (Gate)
        {
            if (loadedFailed) return;
            if (path != worldFile) { path = worldFile; dirty = true; } // first save of a new world, or Save as
            if (!dirty) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
                dirty = false;
            }
            catch (Exception e)
            {
                OnProblem?.Invoke($"MINERSETTINGS the world file could not be written: {e.Message}");
            }
        }
    }

    public static void Reset() { entries = new(StringComparer.Ordinal); legacy = new(StringComparer.Ordinal); path = null; dirty = false; }

    /// <summary>A change: it goes to the world's file when the game saves the world.</summary>
    private static void Save() => dirty = true;
}
