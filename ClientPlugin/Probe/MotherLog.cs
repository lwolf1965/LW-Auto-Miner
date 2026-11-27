using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using ClientPlugin.Flight;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Probe;

/// <summary>
/// LwAutoMiner-mother.log, read only: each mother ship once a second (speed against real movement, brakes, pilot
/// input), and what could hold it (<see cref="ShipHolds"/>) on change and once a minute. Its errors stop only this log.
/// </summary>
internal static class MotherLog
{
    private const double SampleSeconds = 1;
    private const double RepeatHoldsSeconds = 60;
    /// <summary>Marked in the log: the game reports at least this speed, but the ship covers under a tenth of it.</summary>
    private const double SpeedShown = 0.3;

    private sealed class Watch
    {
        public Vector3D Position;
        public Quaternion Orientation;
        public float Speed;
        public long Time;
        public string Holds;
        public long NextHolds;
    }

    private static readonly Dictionary<Entity, Watch> watches = new();
    private static StreamWriter writer;
    private static long next;
    private static int failures;
    private const int MaxFailures = 5;
    private const double AfterFailureSeconds = 15; // longer than one probe scan

    public static void Open(string dataDir)
    {
        if (string.IsNullOrEmpty(dataDir)) return;
        try
        {
            Directory.CreateDirectory(dataDir);
            var path = Path.Combine(dataDir, "LwAutoMiner-mother.log");
            if (File.Exists(path)) File.Copy(path, Path.Combine(dataDir, "LwAutoMiner-mother.previous.log"), overwrite: true);
            writer = new StreamWriter(path, append: false, Encoding.UTF8) { AutoFlush = true };
        }
        catch (Exception e)
        {
            ProbeLog.Warn("Cannot write the mother ship log file: " + e.Message);
        }
    }

    public static void Reset()
    {
        watches.Clear();
        (next, failures) = (0, 0);
        Line("=== world loaded");
    }

    public static void OnUpdate(Session session, ShipScan scan)
    {
        if (writer == null || failures >= MaxFailures || scan == null) return;
        var now = Stopwatch.GetTimestamp();
        if (now < next || !session.Scene.IsCurrentThreadDCS()) return;
        next = now + (long)(SampleSeconds * Stopwatch.Frequency);
        try
        {
            foreach (var (mother, _) in scan.Mothers) Sample(session, mother, now);
        }
        catch (Exception e)
        {
            failures++;
            next = now + (long)(AfterFailureSeconds * Stopwatch.Frequency);
            Line($"failed ({failures} of {MaxFailures} before it stops until the next world load): {e}");
            if (failures >= MaxFailures) ProbeLog.Warn("Mother ship log stopped until the next world load: " + e);
        }
    }

    private static void Sample(Session session, GridInfo mother, long now)
    {
        var grid = mother.Grid;
        var pose = ShipAccess.Transform(grid);
        var speed = ShipAccess.Velocity(grid);
        var text = new StringBuilder($"MOTHER '{mother.Name}' pos=({pose.Position.X:0.000}, {pose.Position.Y:0.000}, " +
                                     $"{pose.Position.Z:0.000}) forward={Round(Vector3.Transform(new Vector3(0, 0, -1), pose.Orientation))} " +
                                     $"up={Round(Vector3.Transform(new Vector3(0, 1, 0), pose.Orientation))} " +
                                     $"speed={speed.Length():0.000} velocity={Round(speed)} " +
                                     $"turnRate={ShipAccess.AngularVelocity(grid).Length():0.0000}");
        if (!watches.TryGetValue(grid.Entity, out var watch)) watches.Add(grid.Entity, watch = new Watch());
        else
        {
            var seconds = (now - watch.Time) / (double)Stopwatch.Frequency;
            var moved = Vector3D.Distance(watch.Position, pose.Position);
            text.Append($" moved={moved:0.000} in {seconds:0.00}s turned={ShipAccess.AngleDegrees(watch.Orientation, pose.Orientation):0.00}deg");
            // Both ends of the second must show the speed: one reading alone is true while starting or stopping.
            var shown = Math.Min(speed.Length(), watch.Speed);
            if (seconds < 2 * SampleSeconds && shown >= SpeedShown && moved < 0.1 * shown * seconds)
                text.Append(" SPEED-BUT-NOT-MOVING");
        }
        (watch.Position, watch.Orientation, watch.Speed, watch.Time) = (pose.Position, pose.Orientation, speed.Length(), now);

        text.Append($" parking={grid.ParkingState} {ShipHolds.Flags(grid.Entity)} pilot={ShipAccess.HasPilot(mother)} " +
                    $"input={(ShipAccess.HasControlData(grid) ? Round(ShipAccess.ReadMovement(grid)) : "none")} " +
                    $"steeringMode={ShipAccess.SteeringModeActive(grid)} dampenersOn={ShipAccess.DampenersOn(grid)}");
        Line(text.ToString());

        var cost = Stopwatch.StartNew();
        var holds = string.Join("\n", ShipHolds.Describe(session, grid).Select(l => "    " + l).OrderBy(l => l, StringComparer.Ordinal));
        var changed = holds != watch.Holds;
        if (!changed && now < watch.NextHolds) return;
        watch.Holds = holds;
        watch.NextHolds = now + (long)(RepeatHoldsSeconds * Stopwatch.Frequency);
        Line($"HOLDS of '{mother.Name}' ({(changed ? "changed" : "repeat")}, {cost.Elapsed.TotalMilliseconds:0.0} ms):\n{holds}");
    }

    private static string Round(Vector3 v) => $"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})";

    private static void Line(string message)
    {
        try
        {
            writer?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {message}");
        }
        catch (Exception e)
        {
            writer = null;
            ProbeLog.Warn("Mother ship log file closed: " + e.Message);
        }
    }
}
