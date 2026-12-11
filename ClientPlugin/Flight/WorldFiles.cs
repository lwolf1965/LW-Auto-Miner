using System;
using System.IO;
using System.Linq;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.GameSystems.GameTimes;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;

namespace ClientPlugin.Flight;

/// <summary>
/// The per-world files of the plugin (Lone 11 Dec: the miners' home and flight records are kept with the world, not for
/// all worlds): two small files per world (miner settings, flight records) in the game's user-data folder
/// (<c>AppDataPath\LwAutoMiner\Worlds</c>), named after the world's save id (<c>WorldSessionComponent.SaveContainerId</c>),
/// as LW Build Planner does. Written when the game saves the world
/// (see <c>WorldSavePatch</c>), so the file always belongs to the save the world goes back to. A world that has no file
/// yet takes the old settings of all worlds once: the first world loaded after the update, with the miners' homes from
/// their newest saved flight. Any file error is logged and never stops the game or a save.
/// </summary>
internal static class WorldFiles
{
    private static string dataDir;
    private static WeakReference<WorldSessionComponent> attached;

    public static void Open(string folder) => dataDir = folder;

    private static string Folder()
    {
        try { return Path.Combine(Singleton<VRageCore>.Instance.AppDataPath, "LwAutoMiner", "Worlds"); }
        catch (Exception) { return dataDir == null ? null : Path.Combine(dataDir, "Worlds"); }
    }

    /// <summary>A world id as a safe file name (letters, digits, '-' and '_'), or null when it has no id yet.</summary>
    public static string FileName(string worldId, string ending = ".miner-settings.json")
    {
        if (string.IsNullOrWhiteSpace(worldId)) return null;
        string name = new(worldId.Trim().Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '-' || c == '_' ? c : '_').ToArray());
        if (name.Trim('_', '-', '0').Length == 0) return null; // an all-zero id: not saved yet
        return (name.Length > 80 ? name.Substring(0, 80) : name) + ending;
    }

    private static string PathOf(WorldSessionComponent world)
    {
        string name = FileName(Convert.ToString(world?.SaveContainerId));
        string folder = Folder();
        return name == null || folder == null ? null : Path.Combine(folder, name);
    }

    /// <summary>The records of the world's flights: the other file next to the settings.</summary>
    private static string FlightsPathOf(WorldSessionComponent world)
    {
        string name = FileName(Convert.ToString(world?.SaveContainerId), ".flights.json");
        string folder = Folder();
        return name == null || folder == null ? null : Path.Combine(folder, name);
    }

    /// <summary>The world's game time (saved with the world, runs while playing), in ticks; 0 when not found (Build Planner's way).</summary>
    private static long GameTimeOf(WorldSessionComponent world)
    {
        try { return world?.OwnedSession?.SessionComponents?.TryGet<GameTimeSessionComponent>()?.CurrentGameTime.Ticks ?? 0; }
        catch (Exception) { return 0; }
    }

    /// <summary>Game thread, a world was loaded: its flight records, miner settings and homes are read.</summary>
    public static void Attach(WorldSessionComponent loaded)
    {
        try
        {
            // First: the homes below may be taken from the records.
            FlightLog.Info("SAVE world file: " + FlightSaveStore.Attach(FlightsPathOf(loaded), GameTimeOf(loaded)));
        }
        catch (Exception e)
        {
            FlightLog.Warn("SAVE reading the world's flight records failed: " + e.Message);
        }
        try
        {
            string path = PathOf(loaded);
            string flag = dataDir == null ? null : Path.Combine(dataDir, "LwAutoMiner-worlds-adopted");
            bool adoptOld = path != null && flag != null && !File.Exists(flag);
            if (MinerSettings.Begin(path, adoptOld))
            {
                MinerSettings.TakeOver(Config.Current.DrillsDownMiners);
                MinerSettings.TakeOverHomes(FlightSaveStore.Read().Where(f => f.MinerName != null && f.MotherName != null)
                    .GroupBy(f => f.MinerName).Select(g => g.OrderBy(f => f.SavedAt).Last())
                    .Select(f => (f.MinerName, f.MotherName, f.MotherId)));
                File.WriteAllText(flag, "The first world after the update took the settings of all worlds.");
            }
            FlightLog.Info(path == null
                ? "MINERSETTINGS this world has no save id yet; its miner settings are written from its first save on."
                : $"MINERSETTINGS world file {Path.GetFileName(path)}{(adoptOld && !File.Exists(path) ? " (new)" : "")}");
        }
        catch (Exception e)
        {
            FlightLog.Warn("MINERSETTINGS reading the world's settings failed: " + e.Message);
        }
        attached = new WeakReference<WorldSessionComponent>(loaded);
    }

    /// <summary>The world was left or closed: its settings and records are not kept.</summary>
    public static void Detach()
    {
        attached = null;
        FlightSaveStore.Detach();
        MinerSettings.Detach();
    }

    /// <summary>The game saves this world (any thread, before the world's state is captured). Never throws.</summary>
    public static void WorldSaving(WorldSessionComponent saving)
    {
        try
        {
            if (attached == null || !attached.TryGetTarget(out WorldSessionComponent current) || !ReferenceEquals(current, saving)) return;
            FlightSaveStore.WorldSaving(FlightsPathOf(saving), GameTimeOf(saving));
            MinerSettings.SaveTo(PathOf(saving));
        }
        catch (Exception e)
        {
            FlightLog.Warn("MINERSETTINGS saving the world's settings failed: " + e.Message);
        }
    }
}
