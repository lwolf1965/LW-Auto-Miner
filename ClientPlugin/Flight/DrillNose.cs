using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal readonly record struct DrillReach(string Name, Vector3 Origin, Vector3 ToCut, Vector3 CutForward);

/// <summary>
/// The nose is where the drills look; grid axes do not tell it. The game places each cut from a point in the drill
/// model: the grid axis from the block towards it is the way the drill looks. All drills must agree.
/// </summary>
internal static class DrillNose
{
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
            var cut = DrillAccess.Cut(drill, true).Transform; // primary action: the one that collects ore
            drills.Add(new DrillReach(block.Name,
                Vector3.Transform((Vector3)(origin.Position - ship.Position), toShip),
                Vector3.Transform((Vector3)(cut.Position - origin.Position), toShip),
                Vector3.Transform(cut.Orientation.GetForward(), toShip)));
        }
        return drills;
    }

    /// <summary>
    /// How far the drill cuts of one mode go ahead of the ship box centre along a world direction: the furthest of all
    /// drills. Null if there is no drill or a cut is not a sphere.
    /// </summary>
    public static double? Reach(GridInfo miner, DrillMode mode, Vector3D from, Vector3D direction)
    {
        double? furthest = null;
        foreach (var block in miner.Blocks)
        {
            var drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            var (shape, transform) = DrillAccess.Cut(drill, mode == DrillMode.Collect);
            if (DrillAccess.Radius(shape) is not { } radius) return null;
            var reach = Vector3D.Dot(transform.Position - from, direction) + radius;
            furthest = System.Math.Max(furthest ?? double.MinValue, reach);
        }
        return furthest;
    }

    public static bool TryFind(GridInfo miner, out Vector3 axis, out string name) =>
        ShipAxes.TryNose(Read(miner).Select(d => d.ToCut), out axis, out name);
}
