using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

internal readonly record struct OreFinding(VoxelMaterialDeposit Deposit, string Source, bool FromMother);

/// <summary>
/// Findings of the miner's own detectors and of its mother ship's shared ones. "Shared" is the game's rule for the HUD
/// away from the mother ship: broadcast on and an antenna on the grid, with no range check.
/// </summary>
internal static class OreSources
{
    public static bool Broadcasts(BlockInfo block) => block.Entity.Data.Has<OreDetectorBroadcastTag>();

    public static bool HasAntenna(GridInfo grid) => grid.Blocks.Any(b => b.Entity.TryGet<AntennaComponent>() != null);

    public static IEnumerable<OreFinding> For(ShipScan scan, GridInfo miner, OreProbe probe)
    {
        foreach (OreFinding finding in Of(miner, probe, sharedOnly: false))
            yield return finding;
        // Only the miner's home. A scan without homes (the recorders) takes every mother ship.
        IEnumerable<GridInfo> homes = miner.Home != null ? new[] { miner.Home } : scan.Mothers.Select(m => m.Grid);
        foreach (GridInfo mother in homes)
        {
            if (!HasAntenna(mother)) continue;
            foreach (OreFinding finding in Of(mother, probe, sharedOnly: true))
                yield return finding;
        }
    }

    private static IEnumerable<OreFinding> Of(GridInfo grid, OreProbe probe, bool sharedOnly)
    {
        foreach (BlockInfo block in grid.Blocks)
        {
            OreDetectorComponent detector = block.Entity.TryGet<OreDetectorBlockServerComponent>()?.Detector;
            if (detector == null || sharedOnly && (!block.Block.Working || !Broadcasts(block))) continue;
            OreProbe.Watch watch = probe.Find(detector);
            if (watch == null) continue;
            string source = $"{grid.Name} / {block.Name}";
            foreach (VoxelMaterialDeposit deposit in watch.Deposits.Values)
                yield return new OreFinding(deposit, source, sharedOnly);
        }
    }
}
