using System.Collections.Generic;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.Items;

namespace ClientPlugin.Flight;

internal static class MinedCargo
{
    /// <summary>Item amounts in the storage blocks, mined apart from the rest.</summary>
    public static (SortedDictionary<string, double> Mined, SortedDictionary<string, double> Other) Read(GridInfo miner)
    {
        var mined = new SortedDictionary<string, double>(System.StringComparer.Ordinal);
        var other = new SortedDictionary<string, double>(System.StringComparer.Ordinal);
        foreach (var block in miner.Blocks)
        {
            if (!CargoStorage.IsStorage(block)) continue;
            foreach (var component in block.Entity.Components)
            {
                if (component is not InventoryComponent inventory) continue;
                foreach (var stack in inventory.Items)
                {
                    var definition = stack.Definition;
                    var path = definition?.ToString();
                    var target = MinedRules.IsMined(definition != null && (definition.Type & ItemTypes.Ore) != 0, path)
                        ? mined : other;
                    var name = OreNames.Short(path) ?? "?";
                    target[name] = target.GetValueOrDefault(name) + (double)stack.Amount;
                }
            }
        }
        return (mined, other);
    }
}
