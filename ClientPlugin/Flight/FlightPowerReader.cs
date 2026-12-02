using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Memory;

namespace ClientPlugin.Flight;

/// <summary>
/// Reads <see cref="FlightPower"/> from the miner's own blocks: each block's largest electricity flow, as the game's
/// resource parts give it. The mother ship's power does not count, docked or not. Read only.
/// </summary>
internal static class FlightPowerReader
{
    private const string Electricity = "Electricity";

    public static FlightPowerSum Read(GridInfo miner)
    {
        FlightPowerSum sum = new();
        using Buffer<ResourceNodeData, Inline4<ResourceNodeData>> buffer =
            Keen.VRage.Library.Memory.Buffer.Inline4<ResourceNodeData>("LwAutoMiner");
        foreach (BlockInfo block in miner.Blocks)
        {
            ResourceContainerComponent store = ShipPower.Store(block);
            bool battery = store is ResourceContainerInventoryComponent &&
                           (store.ResourceType?.ToString()?.Contains(Electricity) ?? false);
            double consumes = 0;
            foreach (IResourceNode node in block.Entity.Components.OfType<IResourceNode>())
            {
                node.GetResources(buffer);
                foreach (ResourceNodeData data in buffer)
                {
                    if (!(data.Resource?.ToString()?.Contains(Electricity) ?? false)) continue;
                    if (!data.IsConsumer) sum.AddSupply(data.Flow().BlockMax);
                    // What a battery takes is charging: not part of flying.
                    else if (!battery) consumes += data.Flow().BlockMax;
                }
                buffer.Clear();
            }
            if (consumes <= 0) continue;
            ThrusterComponent thruster = block.Entity.TryGet<ThrusterComponent>();
            CubeBlockComponent cube = thruster == null ? null : block.Entity.TryGet<CubeBlockComponent>();
            if (cube != null)
                sum.AddThruster((int)cube.BlockOrientation.TransformDirection(thruster.Definition.ThrustDirection),
                    consumes);
            else sum.AddOther(consumes);
        }
        return sum;
    }
}
