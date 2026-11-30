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
/// Reads the asteroid data in the path of the collect cuts, rock and ore alike: how far they can move straight until
/// they reach anything. Read only. <c>Known</c> false: no data or no cut could be read. <c>Distance</c> null: nothing
/// within the range.
/// </summary>
internal static class CollectAhead
{
    public static (bool Known, double? Distance) Look(GridInfo miner, IEnumerable<VoxelStorageComponentBase> bodies,
        Vector3D direction, double range)
    {
        List<VoxelStorageComponentBase> open = bodies.Where(VoxelAccess.IsOpen).ToList();
        bool known = false;
        double? nearest = null;
        foreach (DrillCut cut in DrillAccess.Cuts(miner, collect: true))
        {
            if (cut.Radius is not { } radius) return (false, null);
            foreach (VoxelStorageComponentBase body in open)
            {
                known = true;
                nearest = GapRules.Nearer(nearest, InPath(body, cut.Transform.Position, direction, radius, range));
            }
        }
        return (known, nearest);
    }

    private static double? InPath(VoxelStorageComponentBase body, Vector3D from, Vector3D direction, double radius,
        double range)
    {
        VoxelView view = new(body);
        float cell = view.CellMetres;
        Vector3D a = view.ToCells(from);
        Vector3D b = view.ToCells(from + direction * range);
        Vector3D along = view.ToCells(from + direction) - a; // one metre, in cells
        VoxelBlock data = view.Read(CellBox.Around(a, b, radius / cell));
        if (data == null) return null;

        double? nearest = null;
        foreach ((_, Vector3D point) in data.Solid())
        {
            // Both in the storage's axes and in metres; the second has the length 1.
            double? touch = ReachRules.Touch((point - a) * cell, along * cell, radius);
            if (touch is { } distance && distance <= range) nearest = GapRules.Nearer(nearest, distance);
        }
        return nearest;
    }
}
