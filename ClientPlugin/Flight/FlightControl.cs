using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using ClientPlugin.Probe;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;

namespace ClientPlugin.Flight;

/// <summary>
/// Connects the dialog and keys with the flights. The dialog only queues commands and reads <see cref="Rows"/>; all
/// game access happens in <see cref="OnUpdate"/>, on the server update thread.
/// </summary>
internal static class FlightControl
{
    private abstract record Command;
    private sealed record StartCommand(string Tag, string Ore) : Command;
    private sealed record DockCommand(string Tag) : Command;
    private sealed record DockAllCommand : Command;
    private sealed record StopCommand(string Tag) : Command;
    private sealed record StopAllCommand : Command;

    private const double RowSeconds = 0.5;
    private const double MaxStepSeconds = 0.1;

    private static readonly ConcurrentQueue<Command> Commands = new();
    private static int emergency;
    private static IReadOnlyList<MinerRow> rows;
    private static long lastViewRequest;

    private static WeakReference<Session> current;
    private static MinerFlight flight;
    private static long lastStep, nextRows;
    private static readonly CostMeter scanCost = new(), rowCost = new();
    /// <summary>The last result per miner tag, shown until that miner is docked again or started again.</summary>
    private static readonly Dictionary<string, (string Text, StatusTone Tone, bool LeftDock)> Results = new();
    private static volatile bool canDockAny, canStopAny;

    /// <summary>Null until rows are built for this world; empty when no grid has a miner tag.</summary>
    public static IReadOnlyList<MinerRow> Rows => Volatile.Read(ref rows);
    /// <summary>Whether Dock all changes something. As fresh as <see cref="Rows"/>.</summary>
    public static bool CanDockAny => canDockAny;
    /// <summary>Whether Stop all changes something. As fresh as <see cref="Rows"/>.</summary>
    public static bool CanStopAny => canStopAny;

    public static void RequestStart(string tag, string ore) => Commands.Enqueue(new StartCommand(tag, ore));
    public static void RequestDock(string tag) => Commands.Enqueue(new DockCommand(tag));
    public static void RequestDockAll() => Commands.Enqueue(new DockAllCommand());
    public static void RequestStop(string tag) => Commands.Enqueue(new StopCommand(tag));
    public static void RequestStopAll() => Commands.Enqueue(new StopAllCommand());
    public static void RequestEmergencyStop() => Interlocked.Exchange(ref emergency, 1);

    /// <summary>Server update thread only.</summary>
    public static bool IsAtRock(CubeGridComponent grid) => flight is { AtRock: true } && flight.Grid == grid;

    /// <summary>Called by the open dialog, so that rows are built only when someone looks.</summary>
    public static void KeepRowsFresh() => Interlocked.Exchange(ref lastViewRequest, Stopwatch.GetTimestamp());

    public static void OnUpdate(Session session, bool updateLifetime)
    {
        try
        {
            var scene = ProbeEngine.Host?.Scene?.UserObject as GameCoreScene;
            var world = scene?.GameServer?.TryGet<WorldSessionComponent>();
            if (world == null || !ReferenceEquals(world.OwnedSession, session)) return;

            if (session.IsUnloading)
            {
                flight?.Finish(StopReason.WorldClosing);
                Forget();
                return;
            }
            if (!updateLifetime) return;

            if (current == null || !current.TryGetTarget(out var known) || !ReferenceEquals(known, session))
            {
                if (flight is { Active: true }) FlightLog.Warn("World changed during a flight; the flight is dropped.");
                Forget();
                current = new WeakReference<Session>(session);
            }

            if (!session.Scene.IsCurrentThreadDCS())
                throw new InvalidOperationException("Session.Update ran outside the DCS thread");

            // Stops come first, also while paused or saving.
            if (Interlocked.Exchange(ref emergency, 0) == 1)
            {
                FlightLog.Info("Emergency stop requested.");
                Commands.Clear();
                flight?.Finish(StopReason.Emergency);
            }
            if (world.IsSaving) flight?.Hold();

            var now = Stopwatch.GetTimestamp();
            var dt = Math.Min(MaxStepSeconds, (now - lastStep) / (double)Stopwatch.Frequency);
            lastStep = now;

            // Only the server pause counts: while the server simulates, the safety checks must keep running.
            var paused = world.Pause.IsPaused;
            var viewed = now - Interlocked.Read(ref lastViewRequest) < 2 * Stopwatch.Frequency;
            var rowsDue = viewed && now >= nextRows;
            if (Commands.IsEmpty && flight is not { Active: true } && !rowsDue) return;

            var scanStart = Stopwatch.GetTimestamp();
            var scan = ShipScan.Build(session);
            if (flight is { Active: true }) scanCost.Add(Stopwatch.GetElapsedTime(scanStart));
            RunCommands(session, scan, paused || world.IsSaving);
            if (!paused && !world.IsSaving)
            {
                flight?.Continue();
                flight?.Tick(dt, scan);
            }
            CollectResult(scan);
            // While the dialog is open a flight updates it on every step; else twice a second is enough.
            if (rowsDue || viewed && flight != null)
            {
                nextRows = now + (long)(RowSeconds * Stopwatch.Frequency); // first: a failure must not retry every step
                var rowsStart = Stopwatch.GetTimestamp();
                Volatile.Write(ref rows, BuildRows(scan));
                canDockAny = flight is { CanDock: true };
                canStopAny = flight is { Active: true };
                if (flight != null) rowCost.Add(Stopwatch.GetElapsedTime(rowsStart));
            }
        }
        catch (Exception e)
        {
            FlightLog.Error("Flight control failed: " + e);
            flight?.Finish(StopReason.Error);
        }
    }

    private static void RunCommands(Session session, ShipScan scan, bool cannotStart)
    {
        while (Commands.TryDequeue(out var command))
        {
            switch (command)
            {
                case DockAllCommand:
                    flight?.Recall();
                    break;
                case DockCommand dock when flight?.Tag == dock.Tag:
                    flight.Recall();
                    break;
                case StopAllCommand:
                    flight?.Stop();
                    break;
                case StopCommand stop when flight?.Tag == stop.Tag:
                    flight.Stop();
                    break;
                case StartCommand start when !cannotStart && flight is not { Active: true }:
                    Start(session, scan, start);
                    break;
                case StartCommand start:
                    FlightLog.Info($"Start of {start.Tag} ignored (paused, saving or another flight running).");
                    break;
            }
        }
    }

    private static void Start(Session session, ShipScan scan, StartCommand command)
    {
        var miner = scan.Miners.FirstOrDefault(m => m.MinerTag == command.Tag);
        if (miner == null) return;
        var plan = Preflight.Check(scan, miner, ProbeEngine.Ore, out var refusal);
        if (plan == null)
        {
            FlightLog.Info($"Start of {command.Tag} refused: {FlightText.Refused(refusal)}");
            return;
        }
        var target = OreTargets.Nearest(scan, miner, ProbeEngine.Ore, command.Ore, ShipAccess.BoxCentre(miner.Grid));
        if (target is not { } marker)
        {
            FlightLog.Info($"Start of {command.Tag} refused: no marker for ore '{command.Ore}'");
            return;
        }
        Results.Remove(command.Tag);
        scanCost.Reset();
        rowCost.Reset();
        flight = new MinerFlight(session, plan, marker);
        flight.Start(); // an exception here goes to OnUpdate, which finishes the flight
    }

    private static void CollectResult(ShipScan scan)
    {
        if (flight is { Active: false })
        {
            FlightLog.Info($"{flight.Tag} COST on the game thread during the flight: ship scan {scanCost.Describe()}; " +
                           $"dialog rows {rowCost.Describe()}");
            if (flight.KeepResult) Results[flight.Tag] = (flight.Status, flight.Tone, false);
            flight = null;
            nextRows = 0;
        }
        foreach (var tag in Results.Keys.ToList())
        {
            var miner = scan.Miners.FirstOrDefault(m => m.MinerTag == tag);
            var docked = miner != null && scan.Links.Any(l => l.Grid == miner);
            var (text, tone, leftDock) = Results[tag];
            if (!docked) Results[tag] = (text, tone, true);
            else if (leftDock) Results.Remove(tag);
        }
    }

    private static IReadOnlyList<MinerRow> BuildRows(ShipScan scan)
    {
        var list = new List<MinerRow>();
        foreach (var miner in scan.Miners)
        {
            var plan = Preflight.Check(scan, miner, ProbeEngine.Ore, out var refusal);
            var flying = flight is { Active: true } && flight.Grid == miner.Grid;
            var (status, tone) = flying ? (flight.Status, flight.Tone)
                : Results.TryGetValue(miner.MinerTag, out var result) ? (result.Text, result.Tone)
                : plan != null ? (FlightText.Ready, StatusTone.Normal)
                : (FlightText.Refused(refusal), refusal.Problem == StartProblem.CargoOverMaximum
                    ? StatusTone.Waiting // its text is "Unload waiting"
                    : StatusTone.Normal);
            var load = ShipAccess.ReadCargoLoad(miner);
            list.Add(new MinerRow(miner.MinerTag, miner.Name, status, tone,
                MinerRows.Battery(miner), MinerRows.Hydrogen(miner), MinerRows.Cargo(load), load.OverMax,
                MinerRows.Ores(scan, miner, ProbeEngine.Ore), CanStart: plan != null && flight is not { Active: true },
                CanDock: flying && flight.CanDock, CanStop: flying, MiningOre: flying ? flight.Ore : null));
        }
        return list;
    }

    private static void Forget()
    {
        flight = null;
        current = null;
        Results.Clear();
        canDockAny = canStopAny = false;
        Commands.Clear();
        Volatile.Write(ref rows, null);
    }
}
