using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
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

    public static void Open(string dataDir) =>
        writer = LogFiles.StartNew(dataDir, "LwAutoMiner-mother", "mother ship log file");

    public static void Reset()
    {
        watches.Clear();
        (next, failures) = (0, 0);
        Line("=== world loaded");
    }

    public static void OnUpdate(Session session, ShipScan scan)
    {
        if (writer == null || failures >= MaxFailures || scan == null) return;
        long now = Stopwatch.GetTimestamp();
        if (now < next || !session.Scene.IsCurrentThreadDCS()) return;
        next = now + TickTime.Ticks(SampleSeconds);
        try
        {
            foreach ((GridInfo mother, string _) in scan.Mothers) Sample(session, mother, now);
        }
        catch (Exception e)
        {
            failures++;
            next = now + TickTime.Ticks(AfterFailureSeconds);
            Line($"failed ({failures} of {MaxFailures} before it stops until the next world load): {e}");
            if (failures >= MaxFailures) ProbeLog.Warn("Mother ship log stopped until the next world load: " + e);
        }
    }

    private static void Sample(Session session, GridInfo mother, long now)
    {
        CubeGridComponent grid = mother.Grid;
        WorldTransform pose = ShipAccess.GridTransform(grid);
        Vector3 speed = ShipAccess.Velocity(grid);
        StringBuilder text = new($"MOTHER '{mother.Name}' pos=({pose.Position.X:0.000}, {pose.Position.Y:0.000}, " +
                                     $"{pose.Position.Z:0.000}) forward={Round(Vector3.Transform(new Vector3(0, 0, -1), pose.Orientation))} " +
                                     $"up={Round(Vector3.Transform(new Vector3(0, 1, 0), pose.Orientation))} " +
                                     $"speed={speed.Length():0.000} velocity={Round(speed)} " +
                                     $"turnRate={ShipAccess.AngularVelocity(grid).Length():0.0000}");
        if (!watches.TryGetValue(grid.Entity, out Watch watch)) watches.Add(grid.Entity, watch = new Watch());
        else
        {
            double seconds = TickTime.Seconds(now - watch.Time);
            double moved = Vector3D.Distance(watch.Position, pose.Position);
            text.Append($" moved={moved:0.000} in {seconds:0.00}s turned={ShipAccess.AngleDegrees(watch.Orientation, pose.Orientation):0.00}deg");
            // Both ends of the second must show the speed: one reading alone is true while starting or stopping.
            float shown = Math.Min(speed.Length(), watch.Speed);
            if (seconds < 2 * SampleSeconds && shown >= SpeedShown && moved < 0.1 * shown * seconds)
                text.Append(" SPEED-BUT-NOT-MOVING");
        }
        (watch.Position, watch.Orientation, watch.Speed, watch.Time) = (pose.Position, pose.Orientation, speed.Length(), now);

        text.Append($" parking={grid.ParkingState} {ShipHolds.Flags(grid.Entity)} pilot={ShipAccess.HasPilot(mother)} " +
                    $"input={(ShipAccess.HasControlData(grid) ? Round(ShipAccess.ReadMovement(grid)) : "none")} " +
                    $"steeringMode={ShipAccess.SteeringModeActive(grid)} dampenersOn={ShipAccess.DampenersOn(grid)}");
        Line(text.ToString());

        Stopwatch cost = Stopwatch.StartNew();
        string holds = string.Join("\n",
            ShipHolds.Describe(session, grid).Select(l => "    " + l).OrderBy(l => l, StringComparer.Ordinal));
        bool changed = holds != watch.Holds;
        if (!changed && now < watch.NextHolds) return;
        watch.Holds = holds;
        watch.NextHolds = now + TickTime.Ticks(RepeatHoldsSeconds);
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
