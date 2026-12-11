using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using Keen.VRage.Voxels.Definitions;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels.TerrainBrushes;

namespace ClientPlugin.Record;

/// <summary>One line of the flight log about a drill type; <c>Warn</c>: a mod made something the plugin cannot plan with.</summary>
internal readonly record struct DrillFact(string Text, bool Warn);

/// <summary>
/// What a drill's definition says, one line per drill type of a miner, for the flight log. Mods can change the cut
/// shapes, the drilling speed and the items a drill converts (11 Dec: a stone converter, drills with other cuts), so the
/// log of every flight shows them, not only the log of the developer tools.
/// </summary>
internal static class DrillFacts
{
    public static IReadOnlyList<DrillFact> Read(GridInfo miner)
    {
        List<DrillFact> facts = new();
        Dictionary<DrillDefinition, (string Name, int Count)> types = new();
        foreach (BlockInfo block in miner.Blocks)
        {
            DrillComponent drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            DrillDefinition definition = DrillAccess.Definition(drill);
            types[definition] = types.TryGetValue(definition, out var seen) ? (seen.Name, seen.Count + 1) : (block.Name, 1);
        }
        foreach ((DrillDefinition definition, (string name, int count)) in types)
        {
            bool collectBall = definition.PrimaryBrushShape is SphereShapeDefinition;
            bool removeBall = definition.SecondaryBrushShape is SphereShapeDefinition;
            string conversions = string.Join("; ", definition.AutoConversions.Select(pair =>
                string.Join(" + ", pair.Value.Inputs.Select(Amount)) + " -> " + string.Join(" + ", pair.Value.Outputs.Select(Amount)) +
                $" (for {OreNames.Short(pair.Key.ToString())})"));
            facts.Add(new DrillFact(string.Create(CultureInfo.InvariantCulture,
                $"DRILLTYPE '{name}' x{count} definition='{definition}': collect {DrillAccess.Size(definition.PrimaryBrushShape)}, " +
                $"time x{definition.PrimaryDrillingTimeModifier:0.###}; remove {DrillAccess.Size(definition.SecondaryBrushShape)}, " +
                $"time x{definition.SecondaryDrillingTimeModifier:0.###}; autoConversions=[{conversions}]"), Warn: false));
            if (!collectBall || !removeBall)
                facts.Add(new DrillFact($"DRILLTYPE '{name}' has a cut that is not a ball: the plugin cannot plan the drill area " +
                                        "of this miner (a mod drill?)", Warn: true));
            if (conversions.Length > 0)
                facts.Add(new DrillFact($"DRILLTYPE '{name}' converts items (a mod?): the ore tonnage and the learned kg per cell " +
                                        "are not reliable on this trip", Warn: true));
        }
        return facts;
    }

    private static string Amount(ItemAmount amount) => string.Create(CultureInfo.InvariantCulture,
        $"{(double)amount.Amount:0.###} {OreNames.Short(amount.Item?.ToString())}");
}
