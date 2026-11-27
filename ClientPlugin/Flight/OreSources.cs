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
/// Findings of the miner's own detectors and of the mother ship's shared ones. "Shared" is the game's rule for the HUD
/// away from the mother ship: broadcast on and an antenna on the grid, with no range check.
/// </summary>
internal static class OreSources
{
    public static bool Broadcasts(BlockInfo block) => block.Entity.Data.Has<OreDetectorBroadcastTag>();

    public static bool HasAntenna(GridInfo grid) => grid.Blocks.Any(b => b.Entity.TryGet<AntennaComponent>() != null);

    public static IEnumerable<OreFinding> For(ShipScan scan, GridInfo miner, OreProbe probe)
    {
        foreach (var finding in Of(miner, probe, sharedOnly: false))
            yield return finding;
        foreach (var (mother, _) in scan.Mothers)
        {
            if (!HasAntenna(mother)) continue;
            foreach (var finding in Of(mother, probe, sharedOnly: true))
                yield return finding;
        }
    }

    private static IEnumerable<OreFinding> Of(GridInfo grid, OreProbe probe, bool sharedOnly)
    {
        foreach (var block in grid.Blocks)
        {
            var detector = block.Entity.TryGet<OreDetectorBlockServerComponent>()?.Detector;
            if (detector == null || sharedOnly && (!block.Block.Working || !Broadcasts(block))) continue;
            var watch = probe.Find(detector);
            if (watch == null) continue;
            var source = $"{grid.Name} / {block.Name}";
            foreach (var deposit in watch.Deposits.Values)
                yield return new OreFinding(deposit, source, sharedOnly);
        }
    }
}
