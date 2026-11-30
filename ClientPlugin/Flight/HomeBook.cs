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

    public void Assign(ShipScan scan, Fleet fleet, IReadOnlyList<SavedFlight> loaded)
    {
        foreach (GridInfo miner in scan.Miners)
        {
            GridInfo started = Mother(scan, fleet.ActiveOn(miner.Grid)?.HomeGrid) ?? Docked(scan, miner);
            if (started != null) known.AddOrUpdate(miner.Grid, started.Grid);
            miner.Home = started ??
                         (known.TryGetValue(miner.Grid, out CubeGridComponent before) ? Mother(scan, before) : null) ??
                         Saved(scan, miner, loaded) ??
                         Nearest(scan, ShipAccess.BoxCentre(miner.Grid));
        }
    }

    public void Forget() => known = new ConditionalWeakTable<CubeGridComponent, CubeGridComponent>();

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
        return scan.Mothers.Select(m => m.Grid)
            .Where(m => ResumeRules.Best(loaded, miner.MinerTag, miner.Name, m.Name, now) is { Fits: true })
            .OrderBy(m => Vector3D.Distance(from, ShipAccess.BoxCentre(m.Grid)))
            .FirstOrDefault();
    }

    private static GridInfo Nearest(ShipScan scan, Vector3D from) => scan.Mothers.Select(m => m.Grid)
        .OrderBy(m => Vector3D.Distance(from, ShipAccess.BoxCentre(m.Grid)))
        .FirstOrDefault();
}
