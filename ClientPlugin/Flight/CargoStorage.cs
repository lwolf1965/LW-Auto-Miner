using System.Linq;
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
/// A ship's item inventories in kg. Capacity and Stored: storage blocks only; Stored is the cargo. OtherStored: what
/// all other inventories hold (batteries, reactors, fuel cells and so on). It is part of the ship's weight, not cargo.
/// </summary>
internal readonly record struct CargoSpace(double Capacity, double Stored, double OtherStored)
{
    public double AllStored => Stored + OtherStored;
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
        bool spills = false;
        foreach (Component component in block.Entity.Components)
        {
            if (component is PowerableBlockComponent or ResourceContainerComponent or ItemToResourceConverterComponent)
                return false;
            spills |= component is InventoryBlockDestructionExplosionComponent;
        }
        return spills;
    }

    /// <summary>For the log: the storage space by block name, as "name x count = kg".</summary>
    public static string Describe(GridInfo info) => string.Join("; ", info.Blocks.Where(IsStorage)
        .GroupBy(b => b.Name).OrderBy(g => g.Key, StringComparer.Ordinal)
        .Select(g => FormattableString.Invariant($"{g.Key} x {g.Count()} = {g.Sum(Capacity):0}")));

    private static double Capacity(BlockInfo block) => block.Entity.Components
        .OfType<InventoryComponent>().Sum(i => i.Kilograms().Capacity);

    public static CargoSpace Read(GridInfo info)
    {
        double capacity = 0, stored = 0, other = 0;
        foreach (BlockInfo block in info.Blocks)
        {
            bool storage = IsStorage(block);
            foreach (Component component in block.Entity.Components)
            {
                if (component is not InventoryComponent inventory) continue;
                InventoryMass mass = inventory.Kilograms();
                if (storage)
                {
                    capacity += mass.Capacity;
                    stored += mass.Stored;
                }
                else other += mass.Stored;
            }
        }
        return new CargoSpace(capacity, stored, other);
    }
}
