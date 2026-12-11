using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using ClientPlugin.Flight;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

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
    /// <summary>The grid belongs to the local player (the block owner, or the grid owner). Only such a grid is a miner or a home.</summary>
    public bool Yours;
    /// <summary>A miner's mother ship, as <c>HomeBook</c> gave it; null in a scan that was not given homes.</summary>
    public GridInfo Home;
}

/// <summary>One locked connector seen from <see cref="Block"/>.</summary>
internal sealed record DockLink(GridInfo Grid, BlockInfo Block, GridInfo OtherGrid, Entity OtherRoot);

/// <summary>Snapshot of all grids with functional blocks, their connector links and the homes of the miners.</summary>
internal sealed class ShipScan
{
    public readonly List<GridInfo> Grids = new();
    public readonly List<DockLink> Links = new();
    /// <summary>The homes: grids a miner is docked on, and grids that were a miner's home before.</summary>
    public readonly List<(GridInfo Grid, string Why)> Mothers = new();
    private readonly Dictionary<CubeGridComponent, GridInfo> byGrid = new();

    /// <summary>When the full scan ran (<see cref="Stopwatch.GetTimestamp"/>).</summary>
    public long BuiltAt;
    /// <summary>Functional blocks the game listed at that time, and how many of them were left out as too far: for the log.</summary>
    public int WorldBlocks, FarBlocks;

    public IEnumerable<GridInfo> Miners => Grids.Where(g => g.MinerTag != null).OrderBy(g => g.MinerTag, StringComparer.Ordinal);

    private static readonly ConditionalWeakTable<CubeGridComponent, StrongBox<int>> Numbers = new();
    private static int lastNumber;
    private static readonly ConditionalWeakTable<CubeGridComponent, object> Refused = new();

    /// <summary>
    /// <paramref name="anchors"/> given: only grids within <paramref name="radius"/> metres of one of them are read.
    /// The far ones cost one dictionary lookup per block, no name, no object.
    /// </summary>
    public static ShipScan Build(Session session, IReadOnlyList<Vector3D> anchors = null, double radius = 0)
    {
        Dictionary<CubeGridComponent, bool> near = anchors == null ? null : new();
        ShipScan scan = new() { BuiltAt = Stopwatch.GetTimestamp() };
        Dictionary<CubeGridComponent, GridInfo> byGrid = scan.byGrid;

        foreach (Entity entity in session.GetEntitiesOfType<FunctionalBlockComponent>())
        {
            FunctionalBlockComponent block = entity.TryGet<FunctionalBlockComponent>();
            CubeGridComponent grid = block?.Grid;
            if (grid == null) continue;
            scan.WorldBlocks++;
            if (near != null)
            {
                if (!near.TryGetValue(grid, out bool isNear))
                {
                    Vector3D position = ShipAccess.GridTransform(grid).Position;
                    isNear = anchors.Any(a => Vector3D.Distance(a, position) <= radius);
                    near.Add(grid, isNear);
                }
                if (!isNear)
                {
                    scan.FarBlocks++;
                    continue;
                }
            }
            if (!byGrid.TryGetValue(grid, out GridInfo info))
            {
                info = new GridInfo { Grid = grid, Name = grid.DisplayName.EvaluateText() ?? "" };
                byGrid.Add(grid, info);
                scan.Grids.Add(info);
            }
            info.Blocks.Add(new BlockInfo { Entity = entity, Block = block, Name = block.DisplayName.EvaluateText() ?? "" });
        }

        bool knownPlayer = AccessCheck.TryLocalPlayer(out IdentityId me);
        foreach (GridInfo grid in scan.Grids)
        {
            // Only the local player's own grids are miners or homes: a guest's grid is none, whatever its names say.
            grid.Yours = knownPlayer && AccessCheck.CanUseAll(grid.Blocks.Select(b => b.Entity), grid.Grid, me);
            if (!grid.Yours)
            {
                if (knownPlayer && NameTags.FindMiner(grid.Blocks.Select(b => b.Name).Prepend(grid.Name)) != null
                    && Refused.TryAdd(grid.Grid, null))
                    ProbeLog.Info($"SCAN grid '{grid.Name}' carries a tag but is not yours: not used");
                scan.AddLinks(grid);
                continue;
            }
            grid.MinerTag = NameTags.FindMiner(grid.Blocks.Select(b => b.Name).Prepend(grid.Name));
            if (grid.MinerTag != null)
                grid.Key = $"{grid.MinerTag}#{Numbers.GetValue(grid.Grid, _ => new StrongBox<int>(++lastNumber)).Value}";

            scan.AddLinks(grid);
        }

        scan.FindMothers();
        return scan;
    }

    /// <summary>
    /// No tag tells which grid is a home (Lone 9 Dec): it is the grid a miner is locked to by a connector, or a grid that
    /// was a miner's home before (kept by <see cref="HomeRegistry"/>). Docking a miner on another grid makes that its home.
    /// </summary>
    private void FindMothers()
    {
        Mothers.Clear();
        foreach (GridInfo grid in Grids)
        {
            if (grid.MinerTag != null || !grid.Yours) continue;
            DockLink dock = Links.FirstOrDefault(l => l.OtherGrid == grid && l.Grid.MinerTag != null);
            if (dock != null) Mothers.Add((grid, $"{dock.Grid.MinerTag} is docked on it"));
            else if (HomeRegistry.IsKnown(grid.Grid)) Mothers.Add((grid, "it was a home before"));
        }
        // A grid id is new after every game start, so a world loaded with the miners outside (11 Dec 14:30) has no id to
        // know the home by. The saved name does it, when only one of the player's grids has that name.
        foreach (GridInfo grid in Grids)
        {
            if (grid.MinerTag != null || !grid.Yours || Mothers.Any(m => m.Grid == grid) ||
                !HomeIds.IsKnownName(grid.Name)) continue;
            if (Grids.Count(g => g.MinerTag == null && g.Yours && g.Name == grid.Name) == 1)
                Mothers.Add((grid, "its name was a home before"));
        }
    }

    private void AddLinks(GridInfo grid)
    {
        foreach (BlockInfo block in grid.Blocks)
        {
            ConnectorComponent connector = block.Entity.TryGet<ConnectorComponent>();
            if (connector == null || !connector.IsConnected) continue;
            Entity root = connector.GetConnectedRoot();
            CubeGridComponent other = root?.TryGet<CubeGridComponent>();
            GridInfo otherInfo = null;
            if (other != null) byGrid.TryGetValue(other, out otherInfo);
            Links.Add(new DockLink(grid, block, otherInfo, root));
        }
    }

    /// <summary>
    /// Reads the connector locks again, only on the miners, the mother ships and the grids that were linked:
    /// cheap, and docking never waits for the next full scan. A grid that just got linked and is none of those
    /// shows at the next full scan.
    /// </summary>
    public void RefreshLinks()
    {
        HashSet<GridInfo> grids = Links.Select(l => l.Grid).ToHashSet();
        foreach (GridInfo miner in Grids) if (miner.MinerTag != null) grids.Add(miner);
        foreach ((GridInfo mother, _) in Mothers) grids.Add(mother);
        Links.Clear();
        foreach (GridInfo grid in Grids)
            if (grids.Contains(grid)) AddLinks(grid);
        FindMothers();
    }

    /// <summary>Changes when grids, block counts, names, docking or the homes change.</summary>
    public string Layout()
    {
        IOrderedEnumerable<string> parts = Grids.Select(g => $"{g.Name}:{g.Blocks.Count}")
            .Concat(Links.Select(l => $"{l.Grid.Name}/{l.Block.Name}>{l.OtherGrid?.Name}"))
            .Concat(Mothers.Select(m => "M:" + m.Grid.Name))
            .Concat(Miners.Select(m => "T:" + m.MinerTag + m.Name))
            .OrderBy(s => s, StringComparer.Ordinal);
        return new StringBuilder().AppendJoin('|', parts).ToString();
    }
}
