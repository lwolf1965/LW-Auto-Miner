using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// What the asteroid data holds ahead of the remove cuts. <c>Known</c> is false when no asteroid data could be read;
/// then nothing is known about ore. <c>Ores</c> counts the ore cells (about 1 m each) by ore name.
/// </summary>
internal sealed record OreReport(bool Known, IReadOnlyDictionary<string, int> Ores)
{
    /// <summary>No data counts as ore: remove destroys it, collect does not.</summary>
    public bool Collect => !Known || Ores.Count > 0;

    public bool OreSeen => Ores.Count > 0;

    public string Describe() => !Known ? "no asteroid data" :
        Ores.Count == 0 ? "no ore" : string.Join(", ", Ores.Select(o => $"{o.Key} {o.Value}"));
}

/// <summary>
/// Reads the asteroid data where each remove cut is and will be over the next metres, for any ore. It is the world's
/// own data, finer than what the ore detectors show. Read only.
/// </summary>
internal static class OreAhead
{
    private const double CellMetres = 1;

    public static OreReport Look(GridInfo miner, IEnumerable<VoxelStorageComponentBase> bodies, Vector3D direction,
        double metres)
    {
        var ores = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var known = false;
        var open = bodies.Where(VoxelAccess.IsOpen).ToList();
        foreach (var block in miner.Blocks)
        {
            var drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            var (shape, transform) = DrillAccess.Cut(drill, false);
            if (DrillAccess.Radius(shape) is not { } radius) return new OreReport(false, ores);
            foreach (var body in open)
            {
                known = true;
                Count(body, transform.Position, transform.Position + direction * metres, radius, ores);
            }
        }
        return new OreReport(known, ores);
    }

    private static void Count(VoxelStorageComponentBase body, Vector3D from, Vector3D to, double radius,
        SortedDictionary<string, int> ores)
    {
        var lod = VoxelMap.LodFor(body.VoxelSize);
        var scale = 1 << lod;
        var cell = body.VoxelSize * scale;
        var a = VoxelAccess.ToCells(body, from) / scale;
        var b = VoxelAccess.ToCells(body, to) / scale;
        var reach = radius / cell;
        var min = new Vector3I((int)Math.Floor(Math.Min(a.X, b.X) - reach), (int)Math.Floor(Math.Min(a.Y, b.Y) - reach),
            (int)Math.Floor(Math.Min(a.Z, b.Z) - reach));
        var max = new Vector3I((int)Math.Ceiling(Math.Max(a.X, b.X) + reach), (int)Math.Ceiling(Math.Max(a.Y, b.Y) + reach),
            (int)Math.Ceiling(Math.Max(a.Z, b.Z) + reach));
        var data = VoxelAccess.Read(body, lod, min, max);
        if (data == null) return;

        var index = 0;
        for (var z = 0; z < data.Size.Z; z++)
        for (var y = 0; y < data.Size.Y; y++)
        for (var x = 0; x < data.Size.X; x++)
        {
            var code = data.Codes[index++];
            if (code == 0) continue;
            var point = new Vector3D(data.Min.X + x, data.Min.Y + y, data.Min.Z + z);
            if (!OreSweep.Contains(point, a, b, reach)) continue;
            var name = VoxelAccess.MaterialName((byte)(code - 1));
            if (OreNames.IsOre(name)) ores[name] = ores.GetValueOrDefault(name) + 1;
        }
    }
}
