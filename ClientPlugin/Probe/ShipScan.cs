using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Probe;

internal sealed class BlockInfo
{
    public Entity Entity;
    public FunctionalBlockComponent Block;
    public string Name;
}

internal sealed class GridInfo
{
    public CubeGridComponent Grid;
    public string Name;
    public readonly List<BlockInfo> Blocks = new();
    /// <summary>"[M1]", "[M2]" ... when the grid is tagged as a miner, otherwise null.</summary>
    public string MinerTag;
}

/// <summary>One locked connector seen from <see cref="Block"/>.</summary>
internal sealed record DockLink(GridInfo Grid, BlockInfo Block, GridInfo OtherGrid, Entity OtherRoot);

/// <summary>Snapshot of all grids with functional blocks, their connector links and the tagged mother ship.</summary>
internal sealed class ShipScan
{
    public readonly List<GridInfo> Grids = new();
    public readonly List<DockLink> Links = new();
    public readonly List<(GridInfo Grid, string TaggedBy)> Mothers = new();

    /// <summary>Tagged miners, docked or not, ordered by tag.</summary>
    public IEnumerable<GridInfo> Miners => Grids.Where(g => g.MinerTag != null).OrderBy(g => g.MinerTag, StringComparer.Ordinal);

    public static ShipScan Build(Session session)
    {
        var scan = new ShipScan();
        var byGrid = new Dictionary<CubeGridComponent, GridInfo>();

        foreach (var entity in session.GetEntitiesOfType<FunctionalBlockComponent>())
        {
            var block = entity.TryGet<FunctionalBlockComponent>();
            var grid = block?.Grid;
            if (grid == null) continue;
            if (!byGrid.TryGetValue(grid, out var info))
            {
                info = new GridInfo { Grid = grid, Name = grid.DisplayName.EvaluateText() ?? "" };
                byGrid.Add(grid, info);
                scan.Grids.Add(info);
            }
            info.Blocks.Add(new BlockInfo { Entity = entity, Block = block, Name = block.DisplayName.EvaluateText() ?? "" });
        }

        foreach (var grid in scan.Grids)
        {
            var taggedBy = FindTag(grid);
            if (taggedBy != null) scan.Mothers.Add((grid, taggedBy));
            else grid.MinerTag = NameTags.FindMiner(grid.Blocks.Select(b => b.Name).Prepend(grid.Name));

            foreach (var block in grid.Blocks)
            {
                var connector = block.Entity.TryGet<ConnectorComponent>();
                if (connector == null || !connector.IsConnected) continue;
                var root = connector.GetConnectedRoot();
                var other = root?.TryGet<CubeGridComponent>();
                GridInfo otherInfo = null;
                if (other != null) byGrid.TryGetValue(other, out otherInfo);
                scan.Links.Add(new DockLink(grid, block, otherInfo, root));
            }
        }

        return scan;
    }

    private static string FindTag(GridInfo grid)
    {
        if (NameTags.IsMother(grid.Name)) return $"grid name '{grid.Name}'";
        var block = grid.Blocks.FirstOrDefault(b => NameTags.IsMother(b.Name));
        return block == null ? null : $"block '{block.Name}'";
    }

    /// <summary>Changes when grids, block counts, names, docking or the mother ship change.</summary>
    public string Layout()
    {
        var parts = Grids.Select(g => $"{g.Name}:{g.Blocks.Count}")
            .Concat(Links.Select(l => $"{l.Grid.Name}/{l.Block.Name}>{l.OtherGrid?.Name}"))
            .Concat(Mothers.Select(m => "M:" + m.TaggedBy))
            .Concat(Miners.Select(m => "T:" + m.MinerTag + m.Name))
            .OrderBy(s => s, StringComparer.Ordinal);
        return new StringBuilder().AppendJoin('|', parts).ToString();
    }
}
