using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using ClientPlugin.Probe;
using ClientPlugin.Settings;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Connects the dialog and keys with the flights. The dialog only queues commands and reads <see cref="Rows"/>; all
/// game access happens in <see cref="OnUpdate"/>, on the server update thread.
/// </summary>
internal static class FlightControl
{
    private abstract record Command;
    private sealed record StartCommand(string Key, OreTarget Picked) : Command;
    private sealed record DockCommand(string Key) : Command;
    private sealed record DockAllCommand : Command;
    private sealed record StopCommand(string Key) : Command;
    private sealed record StopAllCommand : Command;
    private sealed record SetupCommand(string Key, MinerSetup Setup) : Command;

    private const double RowSeconds = 0.5;
    private const double MaxStepSeconds = 0.1;
    private const double PilotSeconds = 0.5;

    private static readonly ConcurrentQueue<Command> Commands = new();
    private static int emergency;
    private static IReadOnlyList<MinerRow> rows;
    private static long lastViewRequest;

    private static WeakReference<Session> current;
    private static readonly Fleet fleet = new();
    private static readonly MutualWait mutualWait = new();
    private static long lastStep, nextRows, nextPilotCheck, nextWarm;
    private static ShipScan cachedScan;
    private static int reusedScans;
    private static long lastWholeWorld;
    /// <summary>The ore markers were offered to the count without the dialog (after a load), and all are counted.</summary>
    private static bool oreOffered, oreWarmed;
    private const double WarmSeconds = 0.1;
    /// <summary>A big world costs a lot to scan: the full scan runs at 4 Hz, the steps between use its grids (positions are live).</summary>
    private const double FullScanSeconds = 0.25;
    /// <summary>Grids farther than this from every miner and mother ship are skipped by the scan (2 km and some margin).</summary>
    private const double NearMetres = 2500;
    /// <summary>The scan that reads every grid of the world runs this often; between them only the near ones are read.</summary>
    private const double WholeWorldSeconds = 2;
    private static readonly PilotWatch pilots = new();
    private static readonly CostMeter scanCost = new(), rowCost = new();
    private static readonly OreCount oreCount = new();
    private static readonly MinerSheets sheets = new();
    /// <summary>
    /// What is remembered per miner that is not flying (result, go-home tries, base lost, last stop). A pilot or a dock
    /// clears it; one place instead of the lists that were cleared by different events.
    /// </summary>
    private static readonly MinerCases cases = new();
    private static volatile bool canDockAny, canStopAny;
    /// <summary>
    /// The flights in the save file when this world was loaded. Only these can bring a miner home, and only until a
    /// flight of that miner begins.
    /// </summary>
    private static List<SavedFlight> loaded = new();

    /// <summary>Records written during this world join the loaded ones: Dock and going home by itself use them.</summary>
    public static void TakeWritten(SavedFlight flight) => loaded = SaveFormat.Add(loaded, flight);
    private static readonly HomeBook homes = new();
    private static string shownHome;

    /// <summary>Null until rows are built for this world; empty when no grid has a miner tag.</summary>
    public static IReadOnlyList<MinerRow> Rows => Volatile.Read(ref rows);
    /// <summary>Whether Dock all changes something. As fresh as <see cref="Rows"/>.</summary>
    public static bool CanDockAny => canDockAny;
    /// <summary>Whether Stop all changes something. As fresh as <see cref="Rows"/>.</summary>
    public static bool CanStopAny => canStopAny;

    /// <param name="picked">The marker picked in the dialog, as the row had it.</param>
    public static void RequestStart(string key, OreTarget picked) => Commands.Enqueue(new StartCommand(key, picked));
    public static void RequestDock(string key) => Commands.Enqueue(new DockCommand(key));
    public static void RequestDockAll() => Commands.Enqueue(new DockAllCommand());
    public static void RequestStop(string key) => Commands.Enqueue(new StopCommand(key));
    public static void RequestStopAll() => Commands.Enqueue(new StopAllCommand());
    public static void RequestSetup(string key, MinerSetup setup) =>
        Commands.Enqueue(new SetupCommand(key, setup));
    public static void RequestEmergencyStop() => Interlocked.Exchange(ref emergency, 1);

    /// <summary>Server update thread only.</summary>
    public static bool IsAtRock(CubeGridComponent grid) => fleet.ActiveOn(grid) is { AtRock: true };

    /// <summary>Called by the open dialog, so that rows are built only when someone looks.</summary>
    public static void KeepRowsFresh() => Interlocked.Exchange(ref lastViewRequest, Stopwatch.GetTimestamp());

    public static void OnUpdate(Session session, bool updateLifetime)
    {
        try
        {
            if (!ServerWorld.TryFind(session, out _, out WorldSessionComponent world)) return;

            if (session.IsUnloading)
            {
                FinishAll(StopReason.WorldClosing);
                Forget();
                return;
            }
            if (!updateLifetime) return;

            FollowWorld(session, world);
            if (!session.Scene.IsCurrentThreadDCS())
                throw new InvalidOperationException("Session.Update ran outside the DCS thread");

            // Stops come first, also while paused or saving.
            RunEmergencyStop();
            if (world.IsSaving) ForEachFlight(f => f.Hold());
            Step(session, world);
        }
        catch (Exception e)
        {
            FlightLog.Error("Flight control failed: " + e);
            FinishAll(StopReason.Error);
        }
    }

    private static void FinishAll(StopReason reason)
    {
        foreach (MinerFlight flight in fleet.All) flight.Finish(reason);
    }

    /// <summary>A failure in one flight ends that one and leaves the others flying.</summary>
    private static void ForEachFlight(Action<MinerFlight> action)
    {
        foreach (MinerFlight flight in fleet.All)
        {
            try
            {
                action(flight);
            }
            catch (Exception e)
            {
                FlightLog.Error($"{flight.Tag} flight failed: {e}");
                flight.Finish(StopReason.Error);
            }
        }
    }

    /// <summary>Another world than at the last update: nothing is kept, and its save file records are read.</summary>
    private static void FollowWorld(Session session, WorldSessionComponent world)
    {
        if (current != null && current.TryGetTarget(out Session known) && ReferenceEquals(known, session)) return;
        if (fleet.AnyActive) FlightLog.Warn("World changed during a flight; the flights are dropped.");
        Forget();
        current = new WeakReference<Session>(session);
        WorldFiles.Attach(world); // reads the world's flight records first
        loaded = FlightSaveStore.Read().ToList();
        FlightLog.Info($"SAVE at world load: {loaded.Count} saved flight records");
    }

    private static void RunEmergencyStop()
    {
        if (Interlocked.Exchange(ref emergency, 0) != 1) return;
        FlightLog.Info("Emergency stop requested.");
        Commands.Clear();
        FinishAll(StopReason.Emergency);
    }

    /// <summary>One update of a running world: commands, the flight, pilots and dialog rows, each only when due.</summary>
    private static void Step(Session session, WorldSessionComponent world)
    {
        long now = Stopwatch.GetTimestamp();
        double dt = Math.Min(MaxStepSeconds, TickTime.Seconds(now - lastStep));
        lastStep = now;

        // Only the server pause counts: while the server simulates, the safety checks must keep running.
        bool paused = world.Pause.IsPaused;
        bool viewed = now - Interlocked.Read(ref lastViewRequest) < 2 * Stopwatch.Frequency;
        bool rowsDue = viewed && now >= nextRows;
        bool pilotsDue = !paused && !world.IsSaving && now >= nextPilotCheck;
        if (pilotsDue) nextPilotCheck = now + TickTime.Ticks(PilotSeconds);
        // After a load the dialog should show tonnages at once: the markers are counted once without it (4 Dec).
        bool warming = !viewed && !oreWarmed && !paused && !world.IsSaving && now >= nextWarm;
        if (warming) nextWarm = now + TickTime.Ticks(WarmSeconds);
        if (Commands.IsEmpty && !fleet.AnyActive && !rowsDue && !warming && !cases.AnyGoesHome)
        {
            // No new scan just for this: only the seats of the probe's last one are read.
            if (pilotsDue) WatchPilots(ProbeEngine.ScanOf(session));
            return;
        }

        // A command, an open dialog, a warm-up or a new flight needs the newest grids; flights alone can use the last scan.
        bool fullNow = cachedScan == null || !Commands.IsEmpty || rowsDue || warming ||
                       now - cachedScan.BuiltAt >= TickTime.Ticks(FullScanSeconds);
        long scanStart = Stopwatch.GetTimestamp();
        ShipScan scan;
        if (fullNow)
        {
            // Everything is read for commands, the dialog, a new flight and every 2 s (new ships); else only what is near ours.
            bool wholeWorld = cachedScan == null || !Commands.IsEmpty || rowsDue || warming ||
                              now - lastWholeWorld >= TickTime.Ticks(WholeWorldSeconds);
            List<Vector3D> anchors = wholeWorld ? null : Anchors(cachedScan);
            if (anchors is { Count: 0 }) anchors = null; // no ship of ours known: nothing to measure from
            if (anchors == null) lastWholeWorld = now;
            scan = cachedScan = ShipScan.Build(session, anchors, NearMetres);
            if (fleet.AnyActive) scanCost.Add(Stopwatch.GetElapsedTime(scanStart));
        }
        else
        {
            scan = cachedScan;
            scan.RefreshLinks();
            if (fleet.AnyActive) reusedScans++;
        }
        homes.Assign(scan, fleet, loaded);
        HomeRegistry.Update(scan);
        DockWhenHomeIsBack(session, scan, paused || world.IsSaving);
        RunCommands(session, scan, paused || world.IsSaving);
        if (!paused && !world.IsSaving)
        {
            ForEachFlight(f =>
            {
                f.Continue();
                f.Tick(dt, scan);
            });
            StopMinersThatWaitForEachOther(dt);
        }
        CollectResults(scan);
        if (pilotsDue) WatchPilots(scan);
        // While the dialog is open the flights update it on every step; else twice a second is enough.
        if (rowsDue || viewed && fleet.Count > 0) RefreshRows(session, scan, now);
        if (warming) WarmOreCounts(scan, now);
        if (viewed || warming) oreCount.Step(session, scan, now);
    }

    /// <summary>Where the miners and the mother ships of the last scan are.</summary>
    private static List<Vector3D> Anchors(ShipScan last) =>
        last.Grids.Where(g => g.MinerTag != null).Concat(last.Mothers.Select(m => m.Grid))
            .Select(g => ShipAccess.GridTransform(g.Grid).Position).ToList();

    /// <summary>Offers every miner's markers once, then waits until all are counted.</summary>
    private static void WarmOreCounts(ShipScan scan, long now)
    {
        if (!oreOffered)
        {
            if (!scan.Miners.Any()) return;
            foreach (GridInfo miner in scan.Miners) oreCount.Listed(miner.Key, Listed(scan, miner), now, null);
            oreOffered = true;
            return;
        }
        if (oreCount.Idle) oreWarmed = true;
    }

    /// <summary>All of them stop where they are: the player has to sort it out.</summary>
    private static void StopMinersThatWaitForEachOther(double dt)
    {
        List<MinerFlight> waiting = fleet.All.Where(f => f.WaitingFor.Count > 0).ToList();
        List<string> stuck = mutualWait.Update(waiting.ToDictionary(f => f.Key,
            f => (IReadOnlyList<string>)f.WaitingFor.Select(b => b.Key).ToList()), dt);
        if (stuck.Count == 0) return;
        // The names first: a stopped miner waits for nobody.
        List<(MinerFlight Flight, Blocker Other)> stops = waiting.Where(f => stuck.Contains(f.Key))
            .Select(f => (f, f.WaitingFor.FirstOrDefault(b => stuck.Contains(b.Key)) ?? f.WaitingFor[0]))
            .ToList();
        foreach ((MinerFlight flight, Blocker other) in stops) flight.StopWaitingFor(other);
    }

    private static void RefreshRows(Session session, ShipScan scan, long now)
    {
        nextRows = now + TickTime.Ticks(RowSeconds); // first: a failure must not retry every step
        long rowsStart = Stopwatch.GetTimestamp();
        Volatile.Write(ref rows, BuildRows(session, scan, ListedMiners(session, scan), now));
        // Dock all is for every miner, also those of homes that are not listed.
        canDockAny = scan.Miners.Any(m => fleet.ActiveOn(m.Grid) is { } flight ? flight.CanDock : Saved(scan, m) != null);
        canStopAny = fleet.AnyActive;
        if (fleet.Count > 0) rowCost.Add(Stopwatch.GetElapsedTime(rowsStart));
    }

    private static void RunCommands(Session session, ShipScan scan, bool cannotStart)
    {
        while (Commands.TryDequeue(out Command command))
        {
            switch (command)
            {
                case DockAllCommand:
                    ForEachFlight(f => f.Recall());
                    if (cannotStart) break;
                    foreach (GridInfo miner in scan.Miners)
                        if (fleet.ActiveOf(miner.Key) == null) TryResume(session, scan, miner, byItself: false);
                    break;
                case DockCommand dock when fleet.ActiveOf(dock.Key) is { } flying:
                    flying.Recall();
                    break;
                case DockCommand dock when !cannotStart:
                    if (scan.Miners.FirstOrDefault(m => m.Key == dock.Key) is { } stranded)
                        TryResume(session, scan, stranded, byItself: false);
                    break;
                case DockCommand:
                    FlightLog.Info("Dock ignored (paused or saving).");
                    break;
                case StopAllCommand:
                    ForEachFlight(f => f.Stop());
                    break;
                case StopCommand stop:
                    fleet.ActiveOf(stop.Key)?.Stop();
                    break;
                case SetupCommand setup when fleet.ActiveOf(setup.Key) == null:
                    SetSetup(scan, setup);
                    break;
                case StartCommand start when !cannotStart && fleet.ActiveOf(start.Key) == null:
                    Start(session, scan, start);
                    break;
                case StartCommand start:
                    FlightLog.Info($"Start of {start.Key} ignored (paused, saving or already flying).");
                    break;
            }
        }
    }

    /// <summary>The miner's own settings (Apply in its dialog) are kept by its grid name.</summary>
    private static void SetSetup(ShipScan scan, SetupCommand command)
    {
        if (scan.Miners.FirstOrDefault(m => m.Key == command.Key) is not { } miner) return;
        if (!MinerSettings.Set(miner.Name, command.Setup)) return;
        if (cases.Find(command.Key) is { } old) old.Result = null; // a refusal that was for the old setting
        nextRows = 0;
        string spacing = command.Setup.SpacingPercent is { } own ? $"{own} %" : "the plugin setting";
        FlightLog.Info($"{miner.MinerTag} SETUP drills {command.Setup.Drills}, line spacing {spacing} for grid '{miner.Name}'");
    }

    private static void Start(Session session, ShipScan scan, StartCommand command)
    {
        GridInfo miner = scan.Miners.FirstOrDefault(m => m.Key == command.Key);
        if (miner == null) return;
        FlightPlan plan = Preflight.Check(session, scan, miner, ProbeEngine.Ore, out StartRefusal refusal);
        FlightLog.Info($"{miner.MinerTag} POWERCHECK {FlightPowerReader.Read(miner).Describe()}");
        if (plan == null)
        {
            FlightLog.Info($"Start of {command.Key} refused: {FlightText.Refused(refusal)}");
            return;
        }
        IReadOnlyList<OrePoint> points = Listed(scan, miner);
        OrePoint point = OrePoints.Closest(points, command.Picked.Ore, command.Picked.Position, OrePoints.PickReach);
        if (point == null)
        {
            FlightLog.Info($"Start of {command.Key} refused: the picked '{command.Picked.Ore}' marker is gone");
            return;
        }
        if (point.UsedBy != null)
        {
            FlightLog.Info($"Start of {command.Key} refused: the picked '{command.Picked.Ore}' marker is used by {point.UsedBy}");
            return;
        }
        if (Preflight.OreTooSteep(plan, point.Target))
        {
            // Shown on the row until the miner is started again; another ore may be picked.
            string text = FlightText.Refused(new StartRefusal(StartProblem.OreTooSteep));
            cases.Of(command.Key).Result = new LastResult(text, StatusTone.Problem, false);
            nextRows = 0;
            FlightLog.Info($"Start of {command.Key} refused: {text}");
            return;
        }
        LogOreList(command, scan, miner, points, point);
        MinerFlight flight = Begin(new MinerFlight(session, plan, point.Target, fleet, oreCount));
        flight.Start(scan); // an exception here goes to OnUpdate, which finishes the flights
    }

    /// <summary>Log only: what the dropdown had, and what the detectors saw before one deposit was listed once.</summary>
    private static void LogOreList(StartCommand command, ShipScan scan, GridInfo miner, IReadOnlyList<OrePoint> points,
        OrePoint chosen)
    {
        List<OrePoint> seen = OreTargets.Seen(scan, miner, ProbeEngine.Ore).ToList();
        FlightLog.Info($"{miner.MinerTag} ORELIST {points.Count} markers listed, {seen.Count} seen; picked '{chosen.Target.Ore}', " +
                       $"moved {(chosen.Target.Position - command.Picked.Position).Length():0.00} m since the dialog row");
        foreach (OrePoint point in seen)
            FlightLog.Info($"{miner.MinerTag} ORELIST {point.Target.Ore} at=({point.Target.Position.X:0.0}, " +
                           $"{point.Target.Position.Y:0.0}, {point.Target.Position.Z:0.0}) box=({point.Target.BoxSize.X:0.0}, " +
                           $"{point.Target.BoxSize.Y:0.0}, {point.Target.BoxSize.Z:0.0}) distance={point.Distance:0.0} " +
                           $"mother={point.Target.FromMother} source='{point.Target.Source}' " +
                           $"listed={points.Any(p => p.Target == point.Target)}");
    }

    private static MinerFlight Begin(MinerFlight next)
    {
        if (cases.Find(next.Key) is { } begun) begun.Result = null;
        loaded.RemoveAll(f => f.MinerTag == next.Tag && f.MinerName == next.Name && f.MotherName == next.HomeName);
        if (!fleet.AnyActive)
        {
            scanCost.Reset();
            rowCost.Reset();
            reusedScans = 0;
        }
        cachedScan = null;
        fleet.Add(next);
        FlightLog.Info($"{next.Tag} SETTINGS {Config.Current.Describe()}");
        return next;
    }

    /// <summary>
    /// The loaded record for a miner standing outside the dock, or null. One that fits where the miner is comes first;
    /// else the newest record of the miner at this mother ship, which only brings it home from where it is (Lone 3 Dec:
    /// Dock must work wherever the miner is). The first look at each miner is logged.
    /// </summary>
    private static SaveMatch? Saved(ShipScan scan, GridInfo miner)
    {
        if (loaded.Count == 0 || fleet.ActiveOf(miner.Key) != null || miner.Home == null ||
            scan.Links.Any(l => l.Grid == miner)) return null;
        if (ResumeRules.Best(loaded, miner.MinerTag, miner.Name, miner.Home.Name,
                FlightContext.GridPoseOf(miner.Grid)) is not { } match) return null;
        if (cases.Of(miner.Key).NoteSaved(match.Fits))
            FlightLog.Info($"{miner.MinerTag} RESUME possible with Dock{(match.Fits ? "" : " from where it is (no record fits)")}: " +
                           $"nearest record saved in {match.Flight.State} at {match.Flight.SavedAt:HH:mm:ss}, " +
                           $"{match.Metres:0.000} m and {match.Degrees:0.00} deg off");
        return match;
    }

    /// <summary>
    /// A miner whose base is not there stays still (Lone 3 Dec). When the base is back, the miner docks by itself: the
    /// same as the Dock button. Tried again each scan until it begins.
    /// </summary>
    private static void DockWhenHomeIsBack(Session session, ShipScan scan, bool cannotStart)
    {
        foreach ((string key, MinerCase gone) in cases.All())
            if (gone.WaitsForBase && scan.Miners.All(m => m.Key != key)) gone.WaitsForBase = false;
        GoHomeByItself(session, scan, cannotStart);
        foreach (GridInfo miner in scan.Miners)
        {
            if (homes.Lost.Contains(miner.Grid))
            {
                MinerCase lost = cases.Of(miner.Key);
                if (!lost.WaitsForBase)
                {
                    lost.WaitsForBase = true;
                    FlightLog.Info($"{miner.MinerTag} HOME not found: it waits where it is");
                }
                continue;
            }
            if (cases.Find(miner.Key) is not { WaitsForBase: true } waiting || cannotStart ||
                fleet.ActiveOf(miner.Key) != null) continue;
            if (scan.Links.Any(l => l.Grid == miner) || miner.Home == null)
            {
                waiting.WaitsForBase = false;
                continue;
            }
            if (!waiting.BaseBackNoted)
            {
                waiting.BaseBackNoted = true;
                FlightLog.Info($"{miner.MinerTag} HOME '{miner.Home.Name}' is back: docking by itself");
            }
            if (!TryResume(session, scan, miner, byItself: true)) continue;
            waiting.WaitsForBase = false;
            waiting.BaseBackNoted = false;
        }
    }

    private static bool autoHomeChecked;

    /// <summary>
    /// A miner with problems always goes home while it has its base in the antenna link (Lone 4 Dec 21:41), unless a rock or
    /// another grid blocks it: those flights stay stopped for the pilot, who leaves the seat and the miner goes home.
    /// The same as the Dock button. The same stop at the same spot twice calls the pilot instead (Lone 11 Dec).
    /// </summary>
    private static void GoHomeByItself(Session session, ShipScan scan, bool cannotStart)
    {
        if (!autoHomeChecked && !cannotStart)
        {
            autoHomeChecked = true;
            foreach (GridInfo miner in scan.Miners)
            {
                if (miner.Home == null || fleet.ActiveOn(miner.Grid) != null || scan.Links.Any(l => l.Grid == miner) ||
                    ShipAccess.HasPilot(miner)) continue;
                cases.Of(miner.Key).GoesHome = true;
                FlightLog.Info($"{miner.MinerTag} HOME after the load the miner is outside: it goes home by itself");
            }
        }
        foreach ((string key, MinerCase waiting) in cases.All())
        {
            if (!waiting.GoesHome) continue;
            GridInfo miner = scan.Miners.FirstOrDefault(m => m.Key == key);
            if (miner == null)
            {
                waiting.GoesHome = false;
                continue;
            }
            if (scan.Links.Any(l => l.Grid == miner))
            {
                waiting.Docked();
                continue;
            }
            if (cannotStart || miner.Home == null || fleet.ActiveOn(miner.Grid) != null || ShipAccess.HasPilot(miner)) continue;
            waiting.GoesHome = false;
            if (!waiting.CountTry())
            {
                FlightLog.Info($"{miner.MinerTag} HOME by itself: {MinerCase.MaxTries} tries did not dock it, it waits for the pilot");
                continue;
            }
            FlightLog.Info($"{miner.MinerTag} HOME going home by itself, try {waiting.Tries}");
            TryResume(session, scan, miner, byItself: true);
        }
    }

    /// <summary>A flight that ended for a reason the miner can fly home from; not a rock, a grid, a stop or a lost ship.</summary>
    private static bool GoesHomeAfter(StopReason reason) => reason is StopReason.OffLine or StopReason.Rotated or
        StopReason.TooFast or StopReason.WrongWay or StopReason.TimeLimit or StopReason.TurnFailed or
        StopReason.MotherMoved or StopReason.DockingFailed;

    /// <param name="byItself">The miner goes home by itself (a load, a stop): after the dock it goes on mining. A Dock press of the
    /// pilot ends the work in the dock, as before.</param>
    private static bool TryResume(Session session, ShipScan scan, GridInfo miner, bool byItself)
    {
        if (Saved(scan, miner) is not { } match) return false;
        // A record that does not fit the place says only where the dock is: home from here, the way found as in any return.
        SavedFlight saved = match.Fits ? match.Flight : match.Flight with { State = FlightState.FindWayHome, Drill = null };
        FlightPlan plan = Preflight.CheckResume(scan, miner, saved, out string problem);
        FlightState? first = null;
        if (plan != null && !match.Fits) first = FlightState.FindWayHome;
        else if (plan != null)
        {
            DockedPlace place = saved.Dock.ToDockPose().Place(FlightContext.GridPoseOf(plan.Mother.Grid));
            Vector3D pivot = plan.Connector.WorldSpacePivotTransform.Position;
            first = ResumeRules.FirstState(saved, WorldMath.Offset(pivot, place.Pivot), DockPose.Across(pivot, place),
                place.Outward, out problem);
        }
        if (first is not { } state)
        {
            FlightLog.Warn($"{miner.MinerTag} RESUME refused: {problem}");
            return false;
        }
        SavedTarget target = saved.Target;
        OreTarget marker = new(new OreName(target.Ore, target.Label ?? target.Ore), target.Position.ToVector3D(),
            target.BoxSize.ToVector3D(), target.Source, target.FromMother);
        MinerCase held = cases.Of(miner.Key);
        bool goOn = byItself && !held.PilotHome && held.Continues < MinerCase.MaxContinues;
        if (byItself && !goOn)
            FlightLog.Info($"{miner.MinerTag} HOME it goes home and stays there: " +
                           (held.PilotHome ? "a pilot left it" : $"{MinerCase.MaxContinues} stops in a row, the pilot is called"));
        if (goOn) held.Continues++;
        Begin(new MinerFlight(session, plan, marker, fleet, oreCount)).Resume(saved, state, match, goOn);
        return true;
    }

    private static void CollectResults(ShipScan scan)
    {
        foreach (MinerFlight flight in fleet.All.Where(f => !f.Active))
        {
            FlightLog.Info($"{flight.Tag} COST on the game thread during the flights: ship scan {scanCost.Describe()}, reused {reusedScans}x, " +
                           $"world blocks {cachedScan?.WorldBlocks} ({cachedScan?.FarBlocks} too far) in {cachedScan?.Grids.Count} grids; " +
                           $"dialog rows {rowCost.Describe()}");
            if (GoesHomeAfter(flight.EndReason) && scan.Miners.FirstOrDefault(m => m.Key == flight.Key) is { } failed)
                SendHomeAfterStop(flight, failed);
            else if (flight.EndReason == StopReason.None) cases.Of(flight.Key).Continues = 0;
            if (flight.FoundNoRock) oreCount.MarkEmpty(flight.Key, flight.Target, Stopwatch.GetTimestamp());
            if (flight.KeepResult) cases.Of(flight.Key).Result = new LastResult(flight.Status, flight.Tone, false);
            fleet.Remove(flight);
            nextRows = 0;
        }
        foreach ((string key, MinerCase held) in cases.All())
        {
            GridInfo miner = scan.Miners.FirstOrDefault(m => m.Key == key);
            bool docked = miner != null && scan.Links.Any(l => l.Grid == miner);
            if (docked) held.Docked();
            if (held.Result is not { } result) continue;
            if (!docked) held.Result = result with { LeftDock = true };
            else if (result.LeftDock) held.Result = null;
        }
    }

    /// <summary>
    /// The flight ended for a reason the miner can go home from: it does, unless it is the same stop at the same spot as the
    /// one before. A try from the same place cannot work (M2, 11 Dec: the same leg failed seven times), so the pilot is called.
    /// </summary>
    private static void SendHomeAfterStop(MinerFlight flight, GridInfo miner)
    {
        MinerCase held = cases.Of(flight.Key);
        StopSpot stop = new(flight.EndReason, flight.EndState, flight.EndPlace);
        if (held.StoppedAgain(stop))
        {
            held.GoesHome = false;
            FlightLog.Info($"{miner.MinerTag} HOME the same stop again at the same spot ({stop.Reason} in {stop.State}): " +
                           "no new try, it waits for the pilot");
            return;
        }
        held.GoesHome = true;
    }

    /// <summary>
    /// A pilot who takes a miner over clears its last result and gets a white status light; the light goes off when he
    /// leaves. A failure for one miner never ends a flight.
    /// </summary>
    private static void WatchPilots(ShipScan scan)
    {
        if (scan == null) return;
        foreach (GridInfo miner in scan.Miners)
        {
            try
            {
                bool flying = fleet.ActiveOn(miner.Grid) != null;
                PilotChange change = pilots.Update(miner.Key, ShipAccess.HasPilot(miner), flying);
                if (change == PilotChange.None) continue;
                // The pilot sorted it out: what was held against the miner before is old (M2, 11 Dec: after the pilot left, "3 tries
                // did not dock it" was said without a try, from the count of the tries before).
                MinerCase held = cases.Of(miner.Key);
                held.PilotChanged();
                if (change == PilotChange.Left && miner.Home != null && fleet.ActiveOn(miner.Grid) == null)
                    (held.GoesHome, held.PilotHome) = (true, true);
                FlightLog.Info($"PILOT {miner.MinerTag} {change}");
                StatusLightBlocks.Show(miner.MinerTag, miner,
                    change == PilotChange.Entered ? StatusLights.Pilot : StatusLights.Off);
            }
            catch (Exception e)
            {
                FlightLog.Warn($"PILOT {miner.MinerTag} could not be checked: {e.Message}");
            }
        }
    }

    /// <summary>The miners of the home nearest to the player; all when there is no home or the player is not found.</summary>
    private static List<GridInfo> ListedMiners(Session session, ShipScan scan)
    {
        List<GridInfo> all = scan.Miners.ToList();
        List<GridInfo> used = all.Select(m => m.Home).Where(h => h != null).Distinct().ToList();
        if (used.Count == 0 || PlayerPlace.Read(session) is not { } player) return all;
        (GridInfo home, double metres) = used
            .Select(h => (Home: h, Metres: Vector3D.Distance(player, ShipAccess.BoxCentre(h.Grid))))
            .OrderBy(h => h.Metres)
            .First();
        // A miner that waits without a home is listed when there is one base only (4 Dec: it was hidden until docked).
        List<GridInfo> listed = all.Where(m => m.Home == home || m.Home == null && homes.Lost.Contains(m.Grid) && scan.Mothers.Count == 1).ToList();
        string shown = $"'{home.Name}' miners={string.Join(",", listed.Select(m => m.Key))} of {all.Count}, homes={used.Count}";
        if (shown != shownHome)
            FlightLog.Info(FormattableString.Invariant($"ROWS nearest home {shown}, {metres:0} m from the player"));
        shownHome = shown;
        return listed;
    }

    private static IReadOnlyList<MinerRow> BuildRows(Session session, ShipScan scan, List<GridInfo> miners, long now)
    {
        List<MinerRow> list = new();
        foreach (GridInfo miner in miners)
        {
            if (miner.Home == null)
            {
                CargoLoad lostLoad = ShipAccess.ReadCargoLoad(miner);
                list.Add(new MinerRow(miner.Key, miner.MinerTag, miner.Name, FlightText.MinerLost, StatusTone.Problem,
                    MinerRows.Battery(miner), MinerRows.Hydrogen(miner), MinerRows.Cargo(lostLoad), lostLoad.OverMax,
                    oreCount.Listed(miner.Key, new List<OrePoint>(), now, lostLoad.MaxMass),
                    CanStart: false, CanDock: false, CanStop: false, Mining: null,
                    Info: sheets.For(scan, miner, now), Setup: MinerSettings.Of(miner.Name)));
                continue;
            }
            FlightPlan plan = Preflight.Check(session, scan, miner, ProbeEngine.Ore, out StartRefusal refusal);
            MinerFlight flight = fleet.ActiveOn(miner.Grid);
            bool flying = flight != null;
            SaveMatch? saved = flying ? null : Saved(scan, miner);
            (string status, StatusTone tone) = flying ? (flight.Status, flight.Tone)
                : cases.Find(miner.Key)?.Result is { } result ? (result.Text, result.Tone)
                : plan != null ? (FlightText.Ready, StatusTone.Normal)
                // Outside the dock with a home and a way back: not "not docked", Dock brings it home (M2, 11 Dec).
                : saved != null && refusal.Problem == StartProblem.NotDockedOnMother ? (FlightText.WaitsForPilot, StatusTone.Waiting)
                : (FlightText.Refused(refusal), refusal.Problem == StartProblem.CargoOverMaximum
                    ? StatusTone.Waiting // its text is "Unload waiting"
                    : StatusTone.Problem);
            CargoLoad load = ShipAccess.ReadCargoLoad(miner);
            list.Add(new MinerRow(miner.Key, miner.MinerTag, miner.Name, status, tone,
                MinerRows.Battery(miner), MinerRows.Hydrogen(miner), MinerRows.Cargo(load), load.OverMax,
                oreCount.Listed(miner.Key,
                    Listed(scan, miner),
                    now, load.MaxMass),
                CanStart: plan != null && fleet.ActiveOf(miner.Key) == null,
                CanDock: flying ? flight.CanDock : saved != null, CanStop: flying,
                Mining: flying ? oreCount.WithAmount(miner.Key, Mining(flight.Target, miner), now) : null,
                Info: sheets.For(scan, miner, now), Setup: MinerSettings.Of(miner.Name)));
        }
        return list;
    }

    /// <summary>The miner's ore points: those another miner works on, or whose trip would cross its room, are marked used.</summary>
    private static List<OrePoint> Listed(ShipScan scan, GridInfo miner)
    {
        List<OrePoint> points = OrePoints.MarkUsed(OreTargets.List(scan, miner, ProbeEngine.Ore), fleet.TargetsExcept(miner.Key));
        List<Claim> working = fleet.ClaimsExcept(miner.Key).Where(c => c.Work != null).ToList();
        if (working.Count == 0) return points;
        double radius = ShipAccess.TryBoxSize(miner.Grid, out Vector3 size) ? size.Length() / 2 : 0;
        return OrePoints.MarkClashing(points, ShipAccess.BoxCentre(miner.Grid), radius, working);
    }

    private static OrePoint Mining(OreTarget target, GridInfo miner) =>
        new(target, Vector3D.Distance(ShipAccess.BoxCentre(miner.Grid), target.Position));

    private static void Forget()
    {
        WorldFiles.Detach();
        fleet.Clear();
        cachedScan = null;
        lastWholeWorld = 0;
        mutualWait.Forget();
        oreCount.Clear();
        oreOffered = oreWarmed = autoHomeChecked = false;
        sheets.Clear();
        current = null;
        cases.Clear();
        loaded = new List<SavedFlight>();
        homes.Forget();
        HomeRegistry.Forget();
        shownHome = null;
        pilots.Forget();
        canDockAny = canStopAny = false;
        Commands.Clear();
        Volatile.Write(ref rows, null);
    }
}
