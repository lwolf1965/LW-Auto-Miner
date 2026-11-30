using System;
using System.IO;
using ClientPlugin.Probe;

namespace ClientPlugin.Flight;

/// <summary>
/// LwAutoMiner-flight.log: events (also in the probe and game logs) and 10 position samples per second. The previous
/// file is kept.
/// </summary>
internal static class FlightLog
{
    private static StreamWriter writer;
    private static readonly object Gate = new(); // the dialog logs its errors from the UI thread

    public static void Open(string dataDir) => writer = LogFiles.StartNew(dataDir, "LwAutoMiner-flight", "flight log file");

    public static void Info(string message) { ProbeLog.Info("FLIGHT " + message); Line("INFO ", message); }
    public static void Warn(string message) { ProbeLog.Warn("FLIGHT " + message); Line("WARN ", message); }
    public static void Error(string message) { ProbeLog.Error("FLIGHT " + message); Line("ERROR", message); }
    public static void Sample(string message) => Line("DATA ", message);

    private static void Line(string level, string message)
    {
        try
        {
            lock (Gate) writer?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {level} {message}");
        }
        catch (Exception e)
        {
            writer = null; // logging must never stop the flight code
            ProbeLog.Warn("Flight log file closed: " + e.Message);
        }
    }
}
