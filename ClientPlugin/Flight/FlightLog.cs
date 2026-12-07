using System;
using System.IO;
using ClientPlugin.Probe;

namespace ClientPlugin.Flight;

/// <summary>
/// LwAutoMiner-flight.log: events (also in the probe and game logs) and 10 position samples per second. The previous
/// file is kept. A file past <see cref="MaxCharacters"/> is closed and a new one started, so a long game never fills the disk.
/// </summary>
internal static class FlightLog
{
    /// <summary>About 30 MB of text. Settable for the tests only.</summary>
    internal static long MaxCharacters { get; set; } = 30_000_000;

    private static StreamWriter writer;
    private static string folder;
    private static long written;
    private static readonly object Gate = new(); // the dialog logs its errors from the UI thread

    public static void Open(string dataDir)
    {
        folder = dataDir;
        written = 0;
        writer = LogFiles.StartNew(dataDir, "LwAutoMiner-flight", "flight log file");
    }

    /// <summary>Closes the file; later lines are dropped until the next <see cref="Open"/>. For the tests.</summary>
    internal static void Close()
    {
        lock (Gate)
        {
            writer?.Dispose();
            writer = null;
        }
    }

    public static void Info(string message) { ProbeLog.Info("FLIGHT " + message); Line("INFO ", message); }
    public static void Warn(string message) { ProbeLog.Warn("FLIGHT " + message); Line("WARN ", message); }
    public static void Error(string message) { ProbeLog.Error("FLIGHT " + message); Line("ERROR", message); }
    public static void Sample(string message) => Line("DATA ", message);

    private static void Line(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                if (writer == null) return;
                if (written > MaxCharacters)
                {
                    writer.Dispose(); // the file is still open for writing and must be closed before it is copied
                    Open(folder);
                }
                string line = $"{DateTime.Now:HH:mm:ss.fff} {level} {message}";
                writer?.WriteLine(line);
                written += line.Length + 2;
            }
        }
        catch (Exception e)
        {
            writer = null; // logging must never stop the flight code
            ProbeLog.Warn("Flight log file closed: " + e.Message);
        }
    }
}
