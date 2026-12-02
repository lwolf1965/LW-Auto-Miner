using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.Shared.Visuals.Lights;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Writes a look to the miner's blocks that have the status light tag. Server only. A failing light never stops the
/// flight. Colour and on/off stay on the block, as if the player had set them.
/// </summary>
internal static class StatusLightBlocks
{
    public static void Show(string tag, GridInfo miner, StatusLight look)
    {
        int written = 0;
        foreach (BlockInfo block in miner.Blocks.Where(b => NameTags.IsStatusLight(b.Name)))
        {
            try
            {
                List<LightComponent> lights = block.Entity.Components.OfType<LightComponent>().ToList();
                PowerableBlockComponent power = block.Entity.Components.OfType<PowerableBlockComponent>().FirstOrDefault();
                if (lights.Count == 0 || power == null)
                {
                    FlightLog.Warn($"{tag} LIGHT '{block.Name}' is not a light that can be set (lights={lights.Count}, switch={power != null})");
                    continue;
                }
                if (look.On)
                    foreach (LightComponent light in lights)
                        light.LightColor = new ColorSRGB(look.Red, look.Green, look.Blue).ToLinear();
                power.Enabled = look.On;
                written++;
                FlightLog.Info($"{tag} LIGHT '{block.Name}' {look.Name}: enabled={power.Enabled} working={power.Working} " +
                               $"color={lights[0].LightColor} brightness={lights[0].LightBrightness:0.##} parts={lights.Count}");
            }
            catch (Exception e)
            {
                FlightLog.Error($"{tag} LIGHT '{block.Name}' could not be set to {look.Name}: {e}");
            }
        }
        if (written == 0)
            FlightLog.Info($"{tag} LIGHT {look.Name}: no status light set; {miner.Blocks.Count} blocks seen, " +
                           $"light blocks: {LightNames(miner)}");
    }

    /// <summary>For the log: the names of all blocks with a light part, tagged or not.</summary>
    private static string LightNames(GridInfo miner)
    {
        try
        {
            List<string> names = miner.Blocks
                .Where(b => b.Entity.Components.OfType<LightComponent>().Any())
                .Select(b => $"'{b.Name}'")
                .ToList();
            return names.Count == 0 ? "none" : string.Join(", ", names);
        }
        catch (Exception e)
        {
            return "cannot be read: " + e.Message;
        }
    }
}
