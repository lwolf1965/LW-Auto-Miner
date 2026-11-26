using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using HarmonyLib;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels.TerrainBrushes;
using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>One drill in ship axes: from the drill block's origin to the centre of the cut it makes.</summary>
internal readonly record struct DrillReach(string Name, Vector3 Origin, Vector3 ToCut, Vector3 CutForward);

/// <summary>
/// The ship's nose is where the drills look (Lone). The ship's own grid axes say nothing about it. The game places
/// each drill's cut from a point in the drill model; the grid axis from the drill block towards that point is the way
/// the drill looks. All drills must give the same axis.
/// </summary>
internal static class DrillNose
{
    // The game keeps this method protected.
    private static readonly Func<DrillComponent, bool, (ShapeDefinition Shape, WorldTransform Transform)> CutOf =
        AccessTools.MethodDelegate<Func<DrillComponent, bool, (ShapeDefinition, WorldTransform)>>(
            AccessTools.Method(typeof(DrillComponent), "GetShapeArgs"));

    public static IReadOnlyList<DrillReach> Read(GridInfo miner)
    {
        var ship = ShipAccess.Transform(miner.Grid);
        var toShip = Quaternion.Inverse(ship.Orientation);
        var drills = new List<DrillReach>();
        foreach (var block in miner.Blocks)
        {
            var drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            var origin = ShipAccess.Transform(block.Entity);
            var cut = CutOf(drill, true).Transform; // primary action: the one that collects ore
            drills.Add(new DrillReach(block.Name,
                Vector3.Transform((Vector3)(origin.Position - ship.Position), toShip),
                Vector3.Transform((Vector3)(cut.Position - origin.Position), toShip),
                Vector3.Transform(cut.Orientation.GetForward(), toShip)));
        }
        return drills;
    }

    /// <summary>The grid axis all drills look along. False if there are no drills or they do not agree.</summary>
    public static bool TryFind(GridInfo miner, out Vector3 axis, out string name) =>
        ShipAxes.TryNose(Read(miner).Select(d => d.ToCut), out axis, out name);
}
