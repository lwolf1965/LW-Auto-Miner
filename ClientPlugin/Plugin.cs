using System;
using System.Reflection;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using HarmonyLib;
using Keen.VRage.Core.Plugins;

namespace ClientPlugin;

public class Plugin : IPlugin
{
    public const string Name = "LwAutoMiner";
    /// <summary>The only place to change the version (AssemblyInfo.cs uses it). STAGE.FEATURE.FIX.BUILD.</summary>
    public const string Version = "0.1.0.3";

    // Injected by Pulsar.
#pragma warning disable CS0649
    private static Func<string, string, string> GetConfigPath;
#pragma warning restore CS0649

    public Plugin()
    {
        var dataDir = GetConfigPath?.Invoke(Name, null); // the plugin's own data folder, from Pulsar
        ProbeLog.Open(dataDir);
        ProbeLog.Info($"Loaded {Name} {Version} (probe and flight test 1). {BuildInfo()}");
        FlightLog.Open(dataDir);
        ManualRecorder.Open(dataDir);
        MotherLog.Open(dataDir);
        FlightLog.Info($"{Name} {Version}. {BuildInfo()}");
        try
        {
            new Harmony(Name).PatchAll(Assembly.GetExecutingAssembly());
            ProbeLog.Info("Patches applied.");
        }
        catch (Exception e)
        {
            ProbeLog.Error("Patching failed, the probe will not run: " + e);
        }
    }

    /// <summary>Tells builds with the same version apart in the log.</summary>
    private static string BuildInfo()
    {
        var file = Assembly.GetExecutingAssembly().Location;
        return string.IsNullOrEmpty(file) ? "DLL file unknown." : $"DLL written {System.IO.File.GetLastWriteTime(file):yyyy-MM-dd HH:mm:ss}.";
    }
}
