using Keen.VRage.DCS.Components;
using System;
using System.Collections.Generic;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.Items;

namespace ClientPlugin.Flight;

internal static class MinedCargo
{
    /// <summary>Item amounts in the storage blocks, mined apart from the rest.</summary>
    public static (SortedDictionary<string, double> Mined, SortedDictionary<string, double> Other) Read(GridInfo miner)
    {
        SortedDictionary<string, double> mined = new(StringComparer.Ordinal);
        SortedDictionary<string, double> other = new(StringComparer.Ordinal);
        foreach (BlockInfo block in miner.Blocks)
        {
            if (!CargoStorage.IsStorage(block)) continue;
            foreach (Component component in block.Entity.Components)
            {
                if (component is not InventoryComponent inventory) continue;
                foreach (ItemStack stack in inventory.Items)
                {
                    ItemDefinition definition = stack.Definition;
                    string path = definition?.ToString();
                    SortedDictionary<string, double> target = MinedRules.IsMined(
                        definition != null && (definition.Type & ItemTypes.Ore) != 0, path)
                        ? mined : other;
                    string name = OreNames.Short(path) ?? "?";
                    target[name] = target.GetValueOrDefault(name) + stack.Quantity();
                }
            }
        }
        return (mined, other);
    }
}
