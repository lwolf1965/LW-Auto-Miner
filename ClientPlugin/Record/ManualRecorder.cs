using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Flight;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Record;

/// <summary>
/// Records a tagged miner while someone sits in it or one of its drills is on, also during the plugin's own drilling,
/// to study mining. Read only.
/// </summary>
internal static class ManualRecorder
{
    private const double ScanSeconds = 1;
    private const double GraceSeconds = 10;
    private const double MaxStepSeconds = 0.1;

    private sealed class Miner
    {
        public readonly RecordWindow Window = new(GraceSeconds);
        public MiningRecording Recording;
        public GridInfo Info;
    }

    private static readonly Dictionary<CubeGridComponent, Miner> Miners = new();
    private static string folder;
    private static WeakReference<Session> current;
    private static ShipScan scan;
    private static long lastStep, nextScan;
    private static bool stopped;

    public static void Open(string dataDir) => folder = dataDir;

    public static void OnUpdate(Session session, bool updateLifetime)
    {
        try
        {
            if (string.IsNullOrEmpty(folder)) return;
            if (!ServerWorld.TryFind(session, out GameCoreScene scene, out WorldSessionComponent world)) return;

            if (session.IsUnloading)
            {
                EndAll("world closing");
                return;
            }
            if (!updateLifetime) return;

            FollowWorld(session);
            if (stopped) return;

            long now = Stopwatch.GetTimestamp();
            double seconds = Math.Min(MaxStepSeconds, TickTime.Seconds(now - lastStep));
            lastStep = now;

            WorldSessionComponent client = scene.GameClient?.TryGet<WorldSessionComponent>();
            if (client == null || world.Pause.IsPaused || client.Pause.IsPaused || world.IsSaving) return;
            if (!session.Scene.IsCurrentThreadDCS())
                throw new InvalidOperationException("Session.Update ran outside the DCS thread");

            if (now >= nextScan)
            {
                nextScan = now + TickTime.Ticks(ScanSeconds);
                Rescan(session);
            }
            if (scan == null) return;

            foreach (Miner miner in Miners.Values)
                Step(session, miner, seconds);
        }
        catch (Exception e)
        {
            stopped = true;
            ProbeLog.Error("Recorder stopped until the next world load: " + e);
            EndAll("recorder error");
        }
    }

    /// <summary>Another world than at the last update: the recordings end and the recorder starts again.</summary>
    private static void FollowWorld(Session session)
    {
        if (current != null && current.TryGetTarget(out Session known) && ReferenceEquals(known, session)) return;
        EndAll("world changed");
        current = new WeakReference<Session>(session);
        stopped = false;
        lastStep = Stopwatch.GetTimestamp();
        nextScan = lastStep + 10 * Stopwatch.Frequency; // let the world settle first
    }

    private static void Rescan(Session session)
    {
        scan = ShipScan.Build(session);
        Dictionary<CubeGridComponent, GridInfo> found = scan.Miners.ToDictionary(m => m.Grid);
        foreach ((CubeGridComponent grid, Miner miner) in Miners.ToList())
        {
            if (found.ContainsKey(grid)) continue;
            End(miner, "the miner is no longer in the scan", readShip: false);
            Miners.Remove(grid);
        }
        foreach ((CubeGridComponent grid, GridInfo info) in found)
        {
            if (!Miners.TryGetValue(grid, out Miner miner)) Miners.Add(grid, miner = new Miner());
            miner.Info = info;
        }
    }

    private static void Step(Session session, Miner miner, double seconds)
    {
        bool wanted = ShipAccess.HasPilot(miner.Info) || FlightControl.IsAtRock(miner.Info.Grid) ||
                     miner.Info.Blocks.Any(b => b.Entity.TryGet<DrillComponent>() is { CurrentAction: not DrillComponent.ToolAction.None });
        if (!miner.Window.Step(wanted, seconds))
        {
            End(miner, "seat empty and drills off", readShip: true);
            return;
        }

        if (miner.Recording == null)
        {
            string tag = miner.Info.MinerTag.Trim('[', ']');
            string name = $"LwAutoMiner-manual-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{tag}.log";
            miner.Recording = new MiningRecording(Path.Combine(folder, name), miner.Info);
            ProbeLog.Info($"RECORD started for {miner.Info.MinerTag}: {miner.Recording.FilePath}");
        }
        miner.Recording.Tick(seconds, session, scan, miner.Info, ProbeEngine.Ore);
    }

    private static void End(Miner miner, string reason, bool readShip)
    {
        MiningRecording recording = miner.Recording;
        if (recording == null) return;
        miner.Recording = null;
        ProbeLog.Info($"RECORD ended ({reason}): {recording.FilePath}");
        try
        {
            recording.End(reason, readShip ? miner.Info : null);
        }
        catch (Exception e)
        {
            ProbeLog.Warn("Could not close the recording cleanly: " + e.Message);
        }
    }

    /// <summary>The ships are not read: the world may be going away.</summary>
    private static void EndAll(string reason)
    {
        foreach (Miner miner in Miners.Values)
            End(miner, reason, readShip: false);
        Miners.Clear();
        scan = null;
    }
}
