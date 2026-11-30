// From CometWorks/client2-plugin-template (MIT, (c) 2026 Viktor Ferenczi). LW Auto Miner: the folder is given, and
// problems go to the flight log.
using System;
using System.IO;
using System.Xml.Serialization;
using ClientPlugin.Flight;

namespace ClientPlugin.Settings;

/// <summary>Reads and writes Config.xml in the plugin's data folder.</summary>
internal static class ConfigStorage
{
    private static string path;

    /// <summary>
    /// The saved settings, or the defaults when there is no file yet or it cannot be read. A file that cannot be read
    /// is left as it is until the settings dialog is closed.
    /// </summary>
    public static Config Load(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return new Config();
        path = Path.Combine(dataDir, "Config.xml");
        try
        {
            if (!File.Exists(path))
            {
                Config config = new();
                Save(config);
                return config;
            }
            using StreamReader reader = File.OpenText(path);
            return new XmlSerializer(typeof(Config)).Deserialize(reader) as Config ?? new Config();
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SETTINGS not read, the defaults are used: {path}: {e.Message}");
            return new Config();
        }
    }

    public static void Save(Config config)
    {
        if (path == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using StreamWriter writer = File.CreateText(path);
            new XmlSerializer(typeof(Config)).Serialize(writer, config);
        }
        catch (Exception e)
        {
            FlightLog.Warn($"SETTINGS not saved: {path}: {e.Message}");
        }
    }
}
