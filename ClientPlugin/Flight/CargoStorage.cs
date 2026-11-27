using System;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.GameSystems.Explosions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// A ship's item inventories in kg. Capacity and Stored: storage blocks only. OtherStored: all other inventories
/// (batteries and so on), which are weight but not storage space.
/// </summary>
internal readonly record struct CargoSpace(double Capacity, double Stored, double OtherStored)
{
    public double TotalMass => Stored + OtherStored;

    public double MaxTotalMass => Capacity + OtherStored;
}

/// <summary>Which blocks count as storage space: drills, containers, cockpit and connectors.</summary>
internal static class CargoStorage
{
    /// <summary>The game's cargo container block kind.</summary>
    private static readonly Guid CargoContainerKind = new("39699122-1fe4-4ed4-a9e2-9f2797067398");

    public static bool IsStorage(BlockInfo block) =>
        block.Entity.TryGet<DrillComponent>() != null ||
        block.Entity.TryGet<ConnectorComponent>() != null ||
        block.Entity.TryGet<SeatComponent>() != null ||
        IsContainer(block);

    /// <summary>
    /// The cargo container kind, or the same build as other plain containers (crates, lockers, modded ones):
    /// an inventory that spills when destroyed, and no power or resource parts.
    /// </summary>
    private static bool IsContainer(BlockInfo block)
    {
        if (block.Block.Definition.BlockKind?.Guid == CargoContainerKind) return true;
        var spills = false;
        foreach (var component in block.Entity.Components)
        {
            if (component is PowerableBlockComponent or ResourceContainerComponent or ItemToResourceConverterComponent)
                return false;
            spills |= component is InventoryBlockDestructionExplosionComponent;
        }
        return spills;
    }

    public static CargoSpace Read(GridInfo info)
    {
        double capacity = 0, stored = 0, other = 0;
        foreach (var block in info.Blocks)
        {
            var storage = IsStorage(block);
            foreach (var component in block.Entity.Components)
            {
                if (component is not InventoryComponent inventory) continue;
                if (storage)
                {
                    capacity += (double)inventory.Mass.Max;
                    stored += (double)inventory.Mass.Current;
                }
                else other += (double)inventory.Mass.Current;
            }
        }
        return new CargoSpace(capacity, stored, other);
    }
}
