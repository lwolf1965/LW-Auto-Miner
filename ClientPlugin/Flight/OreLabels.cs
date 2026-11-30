using System;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using Keen.VRage.Voxels.Definitions;

namespace ClientPlugin.Flight;

/// <summary>An ore's name as the HUD marker shows it: the name of the item it gives, in the game's language.</summary>
internal static class OreLabels
{
    private static bool failed;

    /// <summary><paramref name="key"/> stands in when the game's name cannot be read.</summary>
    public static string For(VoxelMaterialDefinition material, string key)
    {
        try
        {
            string name = Singleton<DefinitionManager>.Instance.GetPostProcessor<VoxelMaterialGameDefinitionPostProcessor>()
                .Get(material).YieldType.DisplayName.EvaluateText();
            return string.IsNullOrWhiteSpace(name) ? key : name;
        }
        catch (Exception e)
        {
            if (!failed) FlightLog.Warn($"The game's ore name cannot be read for '{key}': {e}");
            failed = true;
            return key;
        }
    }
}
