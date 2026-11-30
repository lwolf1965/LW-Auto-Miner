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
    public static OreReport Look(GridInfo miner, IEnumerable<VoxelStorageComponentBase> bodies, Vector3D direction,
        double metres)
    {
        SortedDictionary<string, int> ores = new(StringComparer.Ordinal);
        bool known = false;
        List<VoxelStorageComponentBase> open = bodies.Where(VoxelAccess.IsOpen).ToList();
        foreach (DrillCut cut in DrillAccess.Cuts(miner, collect: false))
        {
            if (cut.Radius is not { } radius) return new OreReport(false, ores);
            Vector3D from = cut.Transform.Position;
            foreach (VoxelStorageComponentBase body in open)
            {
                known = true;
                Count(body, from, from + direction * metres, radius, ores);
            }
        }
        return new OreReport(known, ores);
    }

    private static void Count(VoxelStorageComponentBase body, Vector3D from, Vector3D to, double radius,
        SortedDictionary<string, int> ores)
    {
        VoxelView view = new(body);
        Vector3D a = view.ToCells(from);
        Vector3D b = view.ToCells(to);
        double reach = radius / view.CellMetres;
        VoxelBlock data = view.Read(CellBox.Around(a, b, reach));
        if (data == null) return;

        foreach ((int code, Vector3D point) in data.Solid())
        {
            if (!OreSweep.Contains(point, a, b, reach)) continue;
            string name = VoxelAccess.MaterialOfCode(code);
            if (OreNames.IsOre(name)) ores[name] = ores.GetValueOrDefault(name) + 1;
        }
    }
}
