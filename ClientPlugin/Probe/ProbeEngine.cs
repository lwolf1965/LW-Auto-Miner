using ClientPlugin.Flight;
using System;
using System.Diagnostics;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Probe;

/// <summary>
/// Scans every 10 s on the in-process game server: the ships and the ore detectors the flight needs.
/// </summary>
internal static class ProbeEngine
{
    private const double ScanSeconds = 10;

    /// <summary>Entity captured from InputGameComponent.Init, used to reach the scene.</summary>
    public static Entity Host;

    private static WeakReference<Session> current;
    public static OreProbe Ore { get; private set; } = new();
    private static long nextScan;
    private static bool stopped, remoteWarned;
    private static ShipScan lastScan;

    /// <summary>The probe's last scan of this world, up to 10 s old; null before the first.</summary>
    public static ShipScan ScanOf(Session session) =>
        current != null && current.TryGetTarget(out Session known) && ReferenceEquals(known, session) ? lastScan : null;

    public static void OnUpdate(Session session, bool updateLifetime)
    {
        if (!updateLifetime) return;
        try
        {
            GameCoreScene scene = Host?.Scene?.UserObject as GameCoreScene;
            if (scene == null) return;

            WorldSessionComponent world = scene.GameServer?.TryGet<WorldSessionComponent>();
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

            WorldSessionComponent client = scene.GameClient?.TryGet<WorldSessionComponent>();
            if (client == null || world.Pause.IsPaused || client.Pause.IsPaused || world.IsSaving) return;

            FollowWorld(session);

            long now = Stopwatch.GetTimestamp();
            if (stopped || now < nextScan) return;
            nextScan = now + TickTime.Ticks(ScanSeconds);

            if (!session.Scene.IsCurrentThreadDCS())
                throw new InvalidOperationException("Session.Update ran outside the DCS thread");
            Scan(session);
        }
        catch (Exception e)
        {
            stopped = true;
            ProbeLog.Error("Probe stopped until the next world load: " + e);
        }
    }

    /// <summary>Another world than at the last update: the probe starts again.</summary>
    private static void FollowWorld(Session session)
    {
        if (current != null && current.TryGetTarget(out Session known) && ReferenceEquals(known, session)) return;
        current = new WeakReference<Session>(session);
        Ore = new OreProbe(); // old subscriptions belong to the previous world's entities
        lastScan = null;
        stopped = false;
        nextScan = Stopwatch.GetTimestamp() + TickTime.Ticks(ScanSeconds); // let the world settle first
        ProbeLog.Info("World loaded. First scan in 10 s.");
    }

    /// <summary>A scan of the ships, and the subscriptions to the ore detectors.</summary>
    private static void Scan(Session session)
    {
        ShipScan scan = lastScan = ShipScan.Build(session);
        Ore.Attach(scan);
    }
}
