using System;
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
        WorldTransform ship = ShipAccess.GridTransform(miner.Grid);
        Quaternion toShip = Quaternion.Inverse(ship.Orientation);
        List<DrillReach> drills = new();
        foreach (BlockInfo block in miner.Blocks)
        {
            DrillComponent drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            WorldTransform origin = ShipAccess.Transform(block.Entity);
            WorldTransform cut = DrillAccess.Cut(drill, true).Transform; // primary action: the one that collects ore
            drills.Add(new DrillReach(block.Name,
                Vector3.Transform(WorldMath.Offset(ship.Position, origin.Position), toShip),
                Vector3.Transform(WorldMath.Offset(origin.Position, cut.Position), toShip),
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
        foreach (DrillCut cut in DrillAccess.Cuts(miner, mode == DrillMode.Collect))
        {
            if (cut.Radius is not { } radius) return null;
            double reach = Vector3D.Dot(cut.Transform.Position - from, direction) + radius;
            furthest = Math.Max(furthest ?? double.MinValue, reach);
        }
        return furthest;
    }

    /// <summary>The ship's point, see <see cref="ShipPoint"/>, for drills that look along <paramref name="nose"/>.</summary>
    public static Vector3 ReadShipPoint(GridInfo miner, Vector3 nose) =>
        ShipPoint.Of(ShipAccess.BoxCentreInGrid(miner.Grid), Read(miner).Select(d => d.Origin + d.ToCut).ToList(), nose);

    public static bool TryFind(GridInfo miner, out Vector3 axis, out string name) =>
        ShipAxes.TryNose(Read(miner).Select(d => d.ToCut), out axis, out name);
}
