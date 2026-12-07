using System;
using System.Collections.Generic;
using System.IO;
using Keen.VRage.Library.Diagnostics;

namespace ClientPlugin.Probe;

/// <summary>
/// Writes to the game log (prefix [LwAutoMiner]) and to LwAutoMiner-probe.log, which starts again with each game start.
/// </summary>
internal static class ProbeLog
{
    /// <summary>About 30 MB of text: then the file is moved to the previous one and a new one starts. Settable for the tests only.</summary>
    internal static long MaxCharacters { get; set; } = 30_000_000;

    private static string path;
    private static long written;
    private static readonly object Gate = new(); // the dialog logs its errors from the UI thread
    private static readonly HashSet<string> Failures = new();

    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        try
        {
            Directory.CreateDirectory(dataDir);
            path = Path.Combine(dataDir, "LwAutoMiner-probe.log");
            written = 0;
            File.WriteAllText(path, "");
            Info("Probe log file: " + path);
        }
        catch (Exception e)
        {
            path = null;
            Warn("Cannot write the probe log file, using the game log only: " + e.Message);
        }
    }

    /// <summary>Stops writing to the file until the next <see cref="Open"/>. For the tests.</summary>
    internal static void Close()
    {
        lock (Gate) path = null;
    }

    public static void Info(string message)
    {
        Log.Default?.WriteLine($"[{Plugin.Name}] {message}"); // no game log when the tests run
        ToFile("INFO ", message);
    }

    public static void Warn(string message)
    {
        Log.Default?.WriteLine(LogSeverity.Warning, $"[{Plugin.Name}] {message}");
        ToFile("WARN ", message);
    }

    public static void Error(string message)
    {
        Log.Default?.WriteLine(LogSeverity.Error, $"[{Plugin.Name}] {message}");
        ToFile("ERROR", message);
    }

    /// <summary>A failure is logged once per probe and error type; the other probes continue.</summary>
    public static void Try(string probe, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Info($"    {probe}: FAILED {e.GetType().Name}: {e.Message}");
            if (Failures.Add(probe + e.GetType().Name)) Error($"Probe '{probe}' failed: {e}");
        }
    }

    private static void ToFile(string level, string message)
    {
        if (path == null) return;
        try
        {
            lock (Gate)
            {
                if (written > MaxCharacters)
                {
                    File.Copy(path, Path.ChangeExtension(path, ".previous.log"), overwrite: true);
                    File.WriteAllText(path, "");
                    written = 0;
                }
                string line = $"{DateTime.Now:HH:mm:ss.fff} {level} {message}{Environment.NewLine}";
                File.AppendAllText(path, line);
                written += line.Length;
            }
        }
        catch (Exception e)
        {
            path = null; // logging must never stop the caller
            Log.Default?.WriteLine(LogSeverity.Warning, $"[{Plugin.Name}] Probe log file closed: {e.Message}");
        }
    }
}
