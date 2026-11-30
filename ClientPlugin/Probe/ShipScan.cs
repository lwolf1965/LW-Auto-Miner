using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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
    /// <summary>"[M1]", "[M2]" ...; null if not tagged as a miner.</summary>
    public string MinerTag;
    /// <summary>Tells miners apart in the code, also two with one tag: the same for one grid until the game closes.</summary>
    public string Key;
    /// <summary>A miner's mother ship, as <c>HomeBook</c> gave it; null in a scan that was not given homes.</summary>
    public GridInfo Home;
}

/// <summary>One locked connector seen from <see cref="Block"/>.</summary>
internal sealed record DockLink(GridInfo Grid, BlockInfo Block, GridInfo OtherGrid, Entity OtherRoot);

/// <summary>Snapshot of all grids with functional blocks, their connector links and the tagged mother ship.</summary>
internal sealed class ShipScan
{
    public readonly List<GridInfo> Grids = new();
    public readonly List<DockLink> Links = new();
    public readonly List<(GridInfo Grid, string TaggedBy)> Mothers = new();

    public IEnumerable<GridInfo> Miners => Grids.Where(g => g.MinerTag != null).OrderBy(g => g.MinerTag, StringComparer.Ordinal);

    private static readonly ConditionalWeakTable<CubeGridComponent, StrongBox<int>> Numbers = new();
    private static int lastNumber;

    public static ShipScan Build(Session session)
    {
        ShipScan scan = new();
        Dictionary<CubeGridComponent, GridInfo> byGrid = new();

        foreach (Entity entity in session.GetEntitiesOfType<FunctionalBlockComponent>())
        {
            FunctionalBlockComponent block = entity.TryGet<FunctionalBlockComponent>();
            CubeGridComponent grid = block?.Grid;
            if (grid == null) continue;
            if (!byGrid.TryGetValue(grid, out GridInfo info))
            {
                info = new GridInfo { Grid = grid, Name = grid.DisplayName.EvaluateText() ?? "" };
                byGrid.Add(grid, info);
                scan.Grids.Add(info);
            }
            info.Blocks.Add(new BlockInfo { Entity = entity, Block = block, Name = block.DisplayName.EvaluateText() ?? "" });
        }

        foreach (GridInfo grid in scan.Grids)
        {
            string taggedBy = FindTag(grid);
            if (taggedBy != null) scan.Mothers.Add((grid, taggedBy));
            else grid.MinerTag = NameTags.FindMiner(grid.Blocks.Select(b => b.Name).Prepend(grid.Name));
            if (grid.MinerTag != null)
                grid.Key = $"{grid.MinerTag}#{Numbers.GetValue(grid.Grid, _ => new StrongBox<int>(++lastNumber)).Value}";

            foreach (BlockInfo block in grid.Blocks)
            {
                ConnectorComponent connector = block.Entity.TryGet<ConnectorComponent>();
                if (connector == null || !connector.IsConnected) continue;
                Entity root = connector.GetConnectedRoot();
                CubeGridComponent other = root?.TryGet<CubeGridComponent>();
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
        BlockInfo block = grid.Blocks.FirstOrDefault(b => NameTags.IsMother(b.Name));
        return block == null ? null : $"block '{block.Name}'";
    }

    /// <summary>Changes when grids, block counts, names, docking or the mother ship change.</summary>
    public string Layout()
    {
        IOrderedEnumerable<string> parts = Grids.Select(g => $"{g.Name}:{g.Blocks.Count}")
            .Concat(Links.Select(l => $"{l.Grid.Name}/{l.Block.Name}>{l.OtherGrid?.Name}"))
            .Concat(Mothers.Select(m => "M:" + m.TaggedBy))
            .Concat(Miners.Select(m => "T:" + m.MinerTag + m.Name))
            .OrderBy(s => s, StringComparer.Ordinal);
        return new StringBuilder().AppendJoin('|', parts).ToString();
    }
}
