using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Gives each miner of a scan its home: one of the tagged mother ships. Taken from, the first that is there: its running
/// flight; the mother ship it is docked on; the home it had before in this world; a saved flight that fits it; the
/// nearest mother ship. Server update thread only.
/// </summary>
internal sealed class HomeBook
{
    private ConditionalWeakTable<CubeGridComponent, CubeGridComponent> known = new();

    /// <summary>Miners of the last scan that have a base they started from, which is not in the scan.</summary>
    public HashSet<CubeGridComponent> Lost { get; } = new();

    private readonly HashSet<CubeGridComponent> explained = new();

    public void Assign(ShipScan scan, Fleet fleet, IReadOnlyList<SavedFlight> loaded)
    {
        Lost.Clear();
        foreach (GridInfo miner in scan.Miners)
        {
            GridInfo started = Mother(scan, fleet.ActiveOn(miner.Grid)?.HomeGrid) ?? Docked(scan, miner);
            if (started != null) known.AddOrUpdate(miner.Grid, started.Grid);
            bool remembered = known.TryGetValue(miner.Grid, out CubeGridComponent before);
            miner.Home = started ??
                         (remembered ? Mother(scan, before) : null) ??
                         Saved(scan, miner, loaded);
            // The base it started from is its home, and no other. If that grid is not there (moved far), the miner has
            // no home and stays where it is; when the grid is back it is found again (Lone 3 Dec). Another base is
            // taken only by a miner that has no history at all.
            if (miner.Home == null && !remembered && !HasRecord(miner, loaded))
                miner.Home = Nearest(scan, ShipAccess.BoxCentre(miner.Grid));
            else if (miner.Home == null)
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
    }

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
        GridInfo fitting = scan.Mothers.Select(m => m.Grid)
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

    private static GridInfo Nearest(ShipScan scan, Vector3D from) => scan.Mothers.Select(m => m.Grid)
        .OrderBy(m => Vector3D.Distance(from, ShipAccess.BoxCentre(m.Grid)))
        .FirstOrDefault();
}
