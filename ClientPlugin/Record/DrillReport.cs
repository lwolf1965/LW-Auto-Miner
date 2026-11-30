using Keen.Game2.Simulation.WorldObjects.Tools.Voxels.TerrainBrushes;
using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;
using System;
using System.Collections.Generic;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Record;

/// <summary>
/// Both cuts of every drill and the ship box size, in ship axes from the box centre: how much of the ship's front the
/// cuts cover.
/// </summary>
internal static class DrillReport
{
    public static IEnumerable<string> Lines(GridInfo miner)
    {
        WorldTransform ship = ShipAccess.GridTransform(miner.Grid);
        Quaternion toShip = Quaternion.Inverse(ship.Orientation);
        DEntityContext data = miner.Grid.Entity.Data;
        Vector3D centre = ShipAccess.BoxCentre(miner.Grid);
        yield return data.Has<BoundingBoxData>()
            ? $"ship box size={Format.Vec(data.Get<BoundingBoxData>().BoundingBox.Size)} (grid axes)"
            : "ship box: not present";

        int number = 0;
        foreach (BlockInfo block in miner.Blocks)
        {
            DrillComponent drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            DrillDefinition definition = DrillAccess.Definition(drill);
            Vector3D origin = ShipAccess.Transform(block.Entity).Position;
            yield return FormattableString.Invariant(
                $"drill #{++number} '{block.Name}': block origin from box centre={InShip(origin - centre, toShip)} time modifier collect={definition.PrimaryDrillingTimeModifier:0.###} remove={definition.SecondaryDrillingTimeModifier:0.###}");
            foreach (bool primary in new[] { true, false })
            {
                (ShapeDefinition shape, WorldTransform cut) = DrillAccess.Cut(drill, primary);
                yield return $"  {(primary ? "collect" : "remove ")} cut: {DrillAccess.Size(shape)} " +
                             $"centre from box centre={InShip(cut.Position - centre, toShip)} " +
                             $"cut forward={Format.Vec(Vector3.Transform(cut.Orientation.GetForward(), toShip))} " +
                             $"cut up={Format.Vec(Vector3.Transform(Vector3.Transform(new Vector3(0, 1, 0), cut.Orientation), toShip))}";
            }
        }
    }

    private static string InShip(Vector3D worldOffset, Quaternion toShip) =>
        Format.Vec(Vector3.Transform((Vector3)worldOffset, toShip));
}
