using System;
using System.Diagnostics;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Probe;

/// <summary>
/// Scans every 10 s on the in-process game server (single player / self-hosted).
/// A full report is written when the ship layout or docking changes, and at least every 60 s.
/// </summary>
internal static class ProbeEngine
{
    private const double ScanSeconds = 10;
    private const double ReportSeconds = 60;

    /// <summary>Entity captured from InputGameComponent.Init, used to reach the scene.</summary>
    public static Entity Host;

    private static WeakReference<Session> current;
    private static OreProbe ore = new();
    /// <summary>Ore detector subscriptions of the current world.</summary>
    public static OreProbe Ore => ore;
    private static DetectionWatch detection = new();
    private static long nextScan, nextReport;
    private static string lastLayout;
    private static int reportNumber;
    private static bool stopped, remoteWarned;

    public static void OnUpdate(Session session, bool updateLifetime)
    {
        if (!updateLifetime) return;
        try
        {
            var scene = Host?.Scene?.UserObject as GameCoreScene;
            if (scene == null) return;

            var world = scene.GameServer?.TryGet<WorldSessionComponent>();
            if (world == null)
            {
                if (!remoteWarned && scene.GameClient != null)
                {
                    remoteWarned = true;
                    ProbeLog.Warn("No in-process game server (joined a remote server?). Probe idle.");
                }
                return;
            }
            if (!ReferenceEquals(world.OwnedSession, session) || session.IsUnloading) return;

            var client = scene.GameClient?.TryGet<WorldSessionComponent>();
            if (client == null || world.Pause.IsPaused || client.Pause.IsPaused || world.IsSaving) return;

            if (current == null || !current.TryGetTarget(out var known) || !ReferenceEquals(known, session))
            {
                current = new WeakReference<Session>(session);
                ore = new OreProbe(); // old subscriptions belong to the previous world's entities
                detection = new DetectionWatch();
                lastLayout = null;
                reportNumber = 0;
                stopped = false;
                nextScan = Stopwatch.GetTimestamp() + Ticks(ScanSeconds); // let the world settle first
                ProbeLog.Info("World loaded. First scan in 10 s.");
            }

            var now = Stopwatch.GetTimestamp();
            if (stopped || now < nextScan) return;
            nextScan = now + Ticks(ScanSeconds);

            if (!session.Scene.IsCurrentThreadDCS())
                throw new InvalidOperationException("Session.Update ran outside the DCS thread");

            var watch = Stopwatch.StartNew();
            var scan = ShipScan.Build(session);
            ore.Attach(scan);
            detection.Update(session, scan); // logs on change, between full reports too

            var layout = scan.Layout();
            if (layout == lastLayout && now < nextReport) return;
            var reason = layout == lastLayout ? "periodic" : lastLayout == null ? "first scan" : "layout or docking changed";
            lastLayout = layout;
            nextReport = now + Ticks(ReportSeconds);
            ShipReport.Write(session, scan, ore, detection, ++reportNumber, reason);
            ProbeLog.Info($"=== end of report {reportNumber} ({watch.Elapsed.TotalMilliseconds:0.0} ms)");
        }
        catch (Exception e)
        {
            stopped = true;
            ProbeLog.Error("Probe stopped until the next world load: " + e);
        }
    }

    private static long Ticks(double seconds) => (long)(seconds * Stopwatch.Frequency);
}
