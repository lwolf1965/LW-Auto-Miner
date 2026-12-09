using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.VRage.DCS.Components;
using System;
using System.Collections.Generic;
using HarmonyLib;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels.TerrainBrushes;
using Keen.VRage.Core;
using Keen.VRage.Voxels.Definitions;

namespace ClientPlugin.Record;

/// <summary>Read-only access to what the game keeps private or protected on a drill.</summary>
internal static class DrillAccess
{
    private static readonly Func<DrillComponent, bool, (ShapeDefinition Shape, WorldTransform Transform)> CutOf =
        AccessTools.MethodDelegate<Func<DrillComponent, bool, (ShapeDefinition, WorldTransform)>>(
            AccessTools.Method(typeof(DrillComponent), "GetShapeArgs"));

    private static readonly AccessTools.FieldRef<DrillComponent, DrillDefinition> DefinitionField =
        AccessTools.FieldRefAccess<DrillComponent, DrillDefinition>("_definition");

    // The field is a DictionaryReader struct. Its name is not written here: Pulsar's compiler also sees
    // VRage.Library.Generator.dll, which has a type of the same name (CS0433, PR review 9 Dec). The struct is read through
    // the interface it implements.
    private static readonly System.Reflection.FieldInfo DetectedField =
        AccessTools.Field(typeof(DrillComponent), "_detectedDrillingContent");

    private static readonly AccessTools.FieldRef<DrillComponent, VoxelMaterialGameDefinitionPostProcessor> MaterialsField =
        AccessTools.FieldRefAccess<DrillComponent, VoxelMaterialGameDefinitionPostProcessor>("_gameMaterials");

    /// <summary>
    /// Called when the plugin loads: a game update that renames what is read here is named in the log at once, not as a
    /// failed flight later.
    /// </summary>
    public static bool Check()
    {
        try
        {
            return CutOf != null && DefinitionField != null && DetectedField != null && MaterialsField != null;
        }
        catch (Exception e)
        {
            FlightLog.Error("DRILLS the game's drill cannot be read (a game update?), flights will fail: " + e);
            return false;
        }
    }

    /// <summary>Primary action is collect, secondary is remove.</summary>
    public static (ShapeDefinition Shape, WorldTransform Transform) Cut(DrillComponent drill, bool primary) => CutOf(drill, primary);

    /// <summary>All drills of a ship with their cuts in one mode.</summary>
    public static IEnumerable<DrillCut> Cuts(GridInfo miner, bool collect)
    {
        foreach (BlockInfo block in miner.Blocks)
        {
            DrillComponent drill = block.Entity.TryGet<DrillComponent>();
            if (drill == null) continue;
            (ShapeDefinition shape, WorldTransform transform) = Cut(drill, collect);
            yield return new DrillCut(block, drill, shape, transform);
        }
    }

    public static double? Radius(ShapeDefinition shape) => shape is SphereShapeDefinition sphere ? sphere.Radius : null;

    public static DrillDefinition Definition(DrillComponent drill) => DefinitionField(drill);

    /// <summary>The materials the drill's last scan found under its active cut, with their amounts.</summary>
    public static IEnumerable<KeyValuePair<VoxelMaterialDefinition, int>> Detected(DrillComponent drill)
    {
        foreach (KeyValuePair<VoxelMaterialDefinition, int> pair in (IReadOnlyDictionary<VoxelMaterialDefinition, int>)DetectedField.GetValue(drill))
            yield return pair;
    }

    /// <summary>The game's drill time of a material, in seconds, before the drill's own modifier.</summary>
    public static double DrillSeconds(DrillComponent drill, VoxelMaterialDefinition material) =>
        MaterialsField(drill).Get(material).DrillTime.TotalSeconds;

    public static string Size(ShapeDefinition shape) => shape switch
    {
        SphereShapeDefinition sphere => FormattableString.Invariant($"sphere radius={sphere.Radius:0.###}"),
        CapsuleShapeDefinition capsule => FormattableString.Invariant($"capsule radius={capsule.Radius:0.###} height={capsule.Height:0.###}"),
        CubeShapeDefinition cube => FormattableString.Invariant($"cube width={cube.Width:0.###} height={cube.Height:0.###} depth={cube.Depth:0.###}"),
        RampShapeDefinition ramp => FormattableString.Invariant($"ramp width={ramp.Width:0.###} height={ramp.Height:0.###} depth={ramp.Depth:0.###}"),
        null => "(no shape)",
        _ => shape.GetType().Name + " (size unknown)",
    };
}
