using Keen.VRage.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels.TerrainBrushes;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Record;

/// <summary>
/// Can the asteroid data be trusted? Compares the materials a running drill reports under its cut with the data inside
/// the same sphere.
/// </summary>
internal static class CutCheck
{
    private const double MaxCellsToCentre = 24; // finer data than this over the radius costs too much

    public static IEnumerable<string> Lines(DrillComponent drill, IEnumerable<VoxelStorageComponentBase> storages)
    {
        (ShapeDefinition shape, WorldTransform cut) =
            DrillAccess.Cut(drill, drill.CurrentAction == DrillComponent.ToolAction.Primary);
        if (shape is not SphereShapeDefinition sphere)
        {
            yield return "cut is not a sphere, not compared";
            yield break;
        }
        IOrderedEnumerable<string> reported = DrillAccess.Detected(drill)
            .Select(p => $"{OreNames.Short(p.Key.ToString())}:{p.Value}")
            .OrderBy(s => s, StringComparer.Ordinal);
        yield return $"drill reports [{string.Join(", ", reported)}]";

        foreach (VoxelStorageComponentBase storage in storages.ToList())
        {
            if (!VoxelAccess.IsOpen(storage)) continue;
            int lod = 0;
            while (sphere.Radius / (storage.VoxelSize * (1 << lod)) > MaxCellsToCentre) lod++;
            SortedDictionary<string, int> counts = VoxelAccess.CountInSphere(storage, lod, cut.Position, sphere.Radius);
            if (counts.Count == 0) continue;
            yield return FormattableString.Invariant($"data says (radius={sphere.Radius:0.##} lod={lod}) ") +
                         $"[{string.Join(", ", counts.Select(c => $"{c.Key}:{c.Value}"))}]";
        }
    }
}
