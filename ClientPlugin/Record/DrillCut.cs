using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels.TerrainBrushes;
using Keen.VRage.Core;

namespace ClientPlugin.Record;

/// <summary>One drill of a ship and where it cuts in one of its two modes.</summary>
internal readonly record struct DrillCut(BlockInfo Block, DrillComponent Drill, ShapeDefinition Shape, WorldTransform Transform)
{
    /// <summary>Null: the cut is not a ball.</summary>
    public double? Radius => DrillAccess.Radius(Shape);
}
