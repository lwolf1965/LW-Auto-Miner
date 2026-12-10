using System;
using System.Reflection;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using ClientPlugin.Settings;
using HarmonyLib;
using Keen.VRage.Core.Plugins;

namespace ClientPlugin;

public class Plugin : IPlugin
{
    public const string Name = "LwAutoMiner";
    /// <summary>The only place to change the version (AssemblyInfo.cs uses it). STAGE.FEATURE.FIX.BUILD.</summary>
    public const string Version = "0.1.2.0";

    // Injected by Pulsar.
#pragma warning disable CS0649
    private static Func<string, string, string> GetConfigPath;
#pragma warning restore CS0649

    public Plugin()
    {
        string dataDir = GetConfigPath?.Invoke(Name, null); // the plugin's own data folder, from Pulsar
        ProbeLog.Open(dataDir);
        ProbeLog.Info($"Loaded {Name} {Version} (probe and flight test 1). {BuildInfo()}");
        FlightLog.Open(dataDir);
        Config.Current = ConfigStorage.Load(dataDir);
        FlightSaveStore.Open(dataDir);
        FlightSaveStore.Written -= FlightControl.TakeWritten;
        FlightSaveStore.Written += FlightControl.TakeWritten;
        OreFactors.OnProblem = FlightLog.Warn;
        OreFactors.Open(dataDir);
        MinerSettings.OnProblem = FlightLog.Warn;
        MinerSettings.Open(dataDir);
        MinerSettings.TakeOver(Config.Current.DrillsDownMiners);
        bool diagnostics = Config.Current.Diagnostics;
        if (diagnostics)
        {
            ManualRecorder.Open(dataDir);
            MotherLog.Open(dataDir);
        }
        FlightLog.Info($"{Name} {Version}. {BuildInfo()}");
        UiTexts.CultureName = GameLanguage.CultureName;
        Config.Current.Apply();
        FlightLog.Info($"SETTINGS loaded: {Config.Current.Describe()}");
        DrillAccess.Check();
        try
        {
            Harmony harmony = new(Name);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            ProbeLog.Info("Patches applied.");
            if (diagnostics) YieldProbe.Install(harmony);
        }
        catch (Exception e)
        {
            ProbeLog.Error("Patching failed, the probe will not run: " + e);
        }
    }

    /// <summary>Called by Pulsar when the player presses the plugin's settings button.</summary>
    public void OpenConfigDialog()
    {
        try
        {
            SettingsScreen.Open();
        }
        catch (Exception e)
        {
            FlightLog.Error("SETTINGS dialog failed: " + e);
        }
    }

    /// <summary>Tells builds with the same version apart in the log.</summary>
    private static string BuildInfo()
    {
        string file = Assembly.GetExecutingAssembly().Location;
        return string.IsNullOrEmpty(file) ? "DLL file unknown." : $"DLL written {System.IO.File.GetLastWriteTime(file):yyyy-MM-dd HH:mm:ss}.";
    }
}
