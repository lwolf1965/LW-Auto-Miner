using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Gives each miner of a scan its home: one of the homes: grids that a miner is docked on, or was before (no tag). Taken
/// from, the first that is there: its running flight; the grid it is docked on; the home it had before in this world; a
/// saved flight that fits it. A miner that was never docked and has no record has no home. Server update thread only.
/// </summary>
internal sealed class HomeBook
{
    private ConditionalWeakTable<CubeGridComponent, CubeGridComponent> known = new();

    /// <summary>Miners of the last scan that have a base they started from, which is not in the scan.</summary>
    public HashSet<CubeGridComponent> Lost { get; } = new();

    private readonly HashSet<CubeGridComponent> explained = new();

    /// <summary>Miners the game had no place for in the last scan; each is logged once.</summary>
    private readonly HashSet<CubeGridComponent> unplaced = new();

    public void Assign(ShipScan scan, Fleet fleet, IReadOnlyList<SavedFlight> loaded)
    {
        Lost.Clear();
        foreach (GridInfo miner in scan.Miners)
        {
            if (!HasPlace(miner.Grid))
            {
                // 7 Dec, game 4.1.1.84: right after a load the game threw NullReference reading a grid's place, and the
                // flight control stopped. The miner waits where it is until the game has its place (Lost: "not found").
                miner.Home = null;
                Lost.Add(miner.Grid);
                if (unplaced.Add(miner.Grid))
                    FlightLog.Info($"{miner.MinerTag} HOME the game has no place for this ship yet (a load or a removal): it waits");
                continue;
            }
            unplaced.Remove(miner.Grid);
            GridInfo started = Mother(scan, fleet.ActiveOn(miner.Grid)?.HomeGrid) ?? Docked(scan, miner);
            if (started != null) known.AddOrUpdate(miner.Grid, started.Grid);
            bool remembered = known.TryGetValue(miner.Grid, out CubeGridComponent before);
            miner.Home = started ??
                         Stored(scan, miner) ??
                         (remembered ? Mother(scan, before) : null) ??
                         Saved(scan, miner, loaded);
            // The base it started from is its home, and no other. If that grid is not there (moved far), the miner has
            // no home and stays where it is; when the grid is back it is found again (Lone 3 Dec). A new home is made
            // by docking the miner on it.
            if (miner.Home == null && (remembered || MinerSettings.HomeOf(miner.Name) != null || HasRecord(miner, loaded)))
            {
                Lost.Add(miner.Grid);
                if (explained.Add(miner.Grid)) ExplainNoFit(scan, miner, loaded);
            }
        }
    }

    public void Forget()
    {
        known = new ConditionalWeakTable<CubeGridComponent, CubeGridComponent>();
        explained.Clear();
        unplaced.Clear();
    }

    /// <summary>True when the game can give the grid's place. False for a grid the game has not set up or is removing.</summary>
    private static bool HasPlace(CubeGridComponent grid) => GameRead.Try(() => ShipAccess.GridTransform(grid), out _);

    /// <summary>The scan's mother ships that have a place; the others cannot be measured to.</summary>
    private static IEnumerable<GridInfo> PlacedMothers(ShipScan scan) =>
        scan.Mothers.Select(m => m.Grid).Where(m => HasPlace(m.Grid));

    /// <summary>
    /// Log only, once per miner (4 Dec 00:04: M1 had records but none fitted after a load): how far the miner is from the
    /// nearest record of each mother ship name, against the limits.
    /// </summary>
    private static void ExplainNoFit(ShipScan scan, GridInfo miner, IReadOnlyList<SavedFlight> loaded)
    {
        Pose now = FlightContext.GridPoseOf(miner.Grid);
        string names = string.Join(", ", scan.Mothers.Select(m => $"'{m.Grid.Name}'"));
        FlightLog.Info($"{miner.MinerTag} HOME no saved flight fits: miner at ({now.Position.X:0.0}, {now.Position.Y:0.0}, " +
                       $"{now.Position.Z:0.0}); limits {ResumeRules.MatchMetres:0} m and {ResumeRules.MatchDegrees:0} deg; " +
                       $"mother ships in the world: {names}");
        foreach (string mother in loaded.Where(f => f.MinerTag == miner.MinerTag && f.MinerName == miner.Name)
                     .Select(f => f.MotherName).Distinct())
        {
            if (ResumeRules.Best(loaded, miner.MinerTag, miner.Name, mother, now) is not { } best) continue;
            Pose saved = best.Flight.Ship.ToPose();
            FlightLog.Info($"{miner.MinerTag} HOME   nearest record of '{mother}': {best.Metres:0.0} m, {best.Degrees:0.0} deg, " +
                           $"{best.Flight.State}, {best.Flight.Why}, saved {best.Flight.SavedAt:HH:mm:ss}, " +
                           $"at ({saved.Position.X:0.0}, {saved.Position.Y:0.0}, {saved.Position.Z:0.0})");
        }
    }

    private static bool HasRecord(GridInfo miner, IReadOnlyList<SavedFlight> loaded) =>
        loaded.Any(f => f.MinerTag == miner.MinerTag && f.MinerName == miner.Name);

    /// <summary>
    /// The home kept in the miner's own config: the grid with the saved id, else the one grid with the saved name (and a
    /// block with the saved connector's name). A grid id is new after every game start. Null when none or more than one.
    /// </summary>
    private static GridInfo Stored(ShipScan scan, GridInfo miner)
    {
        MinerHome home = MinerSettings.HomeOf(miner.Name);
        if (home == null) return null;
        GridInfo[] placed = PlacedMothers(scan).ToArray();
        GridInfo[] byId = placed.Where(m => home.Id != null && HomeRegistry.IdOf(m.Grid) == home.Id).ToArray();
        if (byId.Length == 1) return byId[0];
        GridInfo[] named = placed.Where(m => m.Name == home.Grid &&
                                             (home.Connector == null || m.Blocks.Any(b => b.Name == home.Connector))).ToArray();
        return named.Length == 1 ? named[0] : null;
    }

    /// <summary>The mother ship the miner is docked on, or null.</summary>
    public static GridInfo Docked(ShipScan scan, GridInfo miner) => scan.Links
        .Where(l => l.Grid == miner)
        .Select(l => l.OtherGrid)
        .FirstOrDefault(other => other != null && scan.Mothers.Any(m => m.Grid == other));

    private static GridInfo Mother(ShipScan scan, CubeGridComponent grid) =>
        grid == null ? null : scan.Mothers.Select(m => m.Grid).FirstOrDefault(m => m.Grid == grid);

    /// <summary>A record fits the miner's place; of mother ships with its name, the nearest.</summary>
    private static GridInfo Saved(ShipScan scan, GridInfo miner, IReadOnlyList<SavedFlight> loaded)
    {
        if (loaded.Count == 0) return null;
        Pose now = FlightContext.GridPoseOf(miner.Grid);
        Vector3D from = ShipAccess.BoxCentre(miner.Grid);
        GridInfo fitting = PlacedMothers(scan)
            .Where(m => ResumeRules.Best(loaded, miner.MinerTag, miner.Name, m.Name, now) is { Fits: true })
            .OrderBy(m => Vector3D.Distance(from, ShipAccess.BoxCentre(m.Grid)))
            .FirstOrDefault();
        if (fitting != null) return fitting;
        // No record is near the miner (a world loaded from an older save, or the pilot moved it): its mother ship is
        // still the one named in its records, when that is only one grid (Lone 4 Dec 21:34, M5 loaded 29 m from the dock).
        List<SavedFlight> own = loaded.Where(f => f.MinerTag == miner.MinerTag && f.MinerName == miner.Name).ToList();
        string[] ids = own.Where(f => f.MotherId != null).Select(f => f.MotherId).Distinct().ToArray();
        GridInfo byId = scan.Mothers.Select(m => m.Grid).FirstOrDefault(m => ids.Contains(HomeRegistry.IdOf(m.Grid)));
        if (byId != null) return byId;
        string[] named = own.Select(f => f.MotherName).Distinct().ToArray();
        GridInfo[] same = scan.Mothers.Select(m => m.Grid).Where(m => named.Contains(m.Name)).ToArray();
        return same.Length == 1 ? same[0] : null;
    }
}
