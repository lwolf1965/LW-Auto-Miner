using Keen.VRage.Library.Mathematics;
using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Probe;

internal static class ShipReport
{
    public static void Write(Session session, ShipScan scan, OreProbe ore, DetectionWatch detection, int number, string reason)
    {
        List<GridInfo> miners = scan.Miners.ToList();
        ProbeLog.Info($"=== report {number} ({reason}): grids={scan.Grids.Count}, locked connector links={scan.Links.Count}, " +
                      $"mother ships={scan.Mothers.Count}, tagged miners={miners.Count}");

        if (scan.Mothers.Count == 0)
            ProbeLog.Warn($"No mother ship: put {string.Join(" or ", NameTags.Mother)} in the grid name or in a block name.");
        if (scan.Mothers.Count > 1)
            ProbeLog.Warn("More than one grid has a mother ship tag. All are reported.");
        if (miners.Count == 0)
            ProbeLog.Warn("No miner tagged [M1], [M2] ... in a grid name or block name.");
        foreach (IGrouping<string, GridInfo> duplicate in miners.GroupBy(m => m.MinerTag).Where(g => g.Count() > 1))
            ProbeLog.Warn($"Tag {duplicate.Key} is on {duplicate.Count()} grids: {string.Join(", ", duplicate.Select(m => m.Name))}");

        foreach ((GridInfo mother, string taggedBy) in scan.Mothers)
        {
            ProbeLog.Info($"MOTHER '{mother.Name}' (tag found in {taggedBy})");
            ProbeLog.Try("mother grid", () => MinerProbe.Grid(mother));
            ProbeLog.Try("mother ore detectors", () => MinerProbe.OreDetectors(mother, ore));
            foreach (DockLink link in scan.Links.Where(l => l.Grid == mother))
            {
                ProbeLog.Info($"  PORT '{link.Block.Name}' -> '{link.OtherGrid?.Name ?? "(grid not in scan)"}' " +
                              $"{link.OtherGrid?.MinerTag ?? "(no miner tag)"}");
                ProbeLog.Try("connector", () => MinerProbe.Port(link));
            }
        }

        foreach (GridInfo miner in miners)
        {
            bool docked = scan.Links.Any(l => l.Grid == miner && scan.Mothers.Any(m => m.Grid == l.OtherGrid));
            ProbeLog.Info($"MINER {miner.MinerTag} '{miner.Name}' dockedOnMother={docked}");
            ProbeLog.Try("miner grid", () => MinerProbe.Grid(miner));
            foreach ((GridInfo mother, string _) in scan.Mothers)
                ProbeLog.Try("position", () => MinerProbe.RelativePose(mother, miner));
            ProbeLog.Try("orientation", () => ObstacleProbe.Orientation(miner));
            ProbeLog.Try("movement data", () => MinerProbe.Movement(miner));
            ProbeLog.Try("equipment", () => MinerProbe.Equipment(miner, ore));
            ProbeLog.Try("resources", () => MinerProbe.Resources(miner));
            ProbeLog.Try("cargo", () => MinerProbe.Cargo(miner));
            foreach ((GridInfo mother, string _) in scan.Mothers)
                ProbeLog.Try("nav", () => NavReport.Write(session, scan, mother, miner, ore));
            foreach (string line in detection.Latest(miner))
                ProbeLog.Info("    " + line);
        }
    }

    public static string Describe(VoxelMaterialDeposit deposit)
    {
        Vector3D center = deposit.Bounds.Center;
        return $"material='{deposit.Material}' center=({center.X:0},{center.Y:0},{center.Z:0}) size=({deposit.Bounds.Size.X:0.0},{deposit.Bounds.Size.Y:0.0},{deposit.Bounds.Size.Z:0.0})";
    }
}
