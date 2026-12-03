using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.Library.Memory;

namespace ClientPlugin.Flight;

/// <summary>Charge held against the most that can be held.</summary>
internal readonly record struct Charge(double Now, double Max)
{
    /// <summary>From 0 to 1; null when the ship cannot hold any.</summary>
    public double? Share => Max > 0 ? Now / Max : null;
}

/// <summary>The batteries and hydrogen tanks of a ship, read when asked. Read only.</summary>
internal sealed class ShipPower
{
    private readonly Ship ship;

    public ShipPower(Ship ship) => this.ship = ship;

    /// <summary>The part of a block that holds a resource. Batteries first: their type derives from the tank type.</summary>
    public static ResourceContainerComponent Store(BlockInfo block) =>
        block.Entity.TryGet<ResourceContainerInventoryComponent>() ?? block.Entity.TryGet<ResourceContainerComponent>();

    public Charge Battery() => Total("Electricity", battery: true);

    public Charge Hydrogen() => Total("Hydrogen", battery: false);

    /// <summary>What the ship needs to fly against what its own blocks can give (<see cref="FlightPowerReader"/>).</summary>
    public FlightPower Flight() => FlightPowerReader.Read(ship.Info).Total;

    /// <summary>The same with the thrusters by axis, for the log.</summary>
    public string DescribeFlight() => FlightPowerReader.Read(ship.Info).Describe();

    /// <summary>
    /// What the ship's own blocks draw now, in kW: batteries charging not counted. Not the grid's total: docked, that
    /// is the whole connected network, the mother ship too.
    /// </summary>
    public double Draw()
    {
        double drawn = 0;
        using Buffer<ResourceNodeData, Inline4<ResourceNodeData>> buffer =
            Keen.VRage.Library.Memory.Buffer.Inline4<ResourceNodeData>("LwAutoMiner");
        foreach (BlockInfo block in ship.Info.Blocks)
        {
            ResourceContainerComponent store = Store(block);
            bool charging = store is ResourceContainerInventoryComponent && IsResource(store.ResourceType?.ToString(), "Electricity");
            foreach (IResourceNode node in block.Entity.Components.OfType<IResourceNode>())
            {
                node.GetResources(buffer);
                foreach (ResourceNodeData data in buffer)
                    if (data.IsConsumer && !charging && IsResource(data.Resource?.ToString(), "Electricity"))
                        drawn += data.Flow().Now;
                buffer.Clear();
            }
        }
        return drawn;
    }

    /// <summary>What the batteries, or the tanks, of one resource hold in all.</summary>
    private Charge Total(string resource, bool battery)
    {
        double now = 0, max = 0;
        foreach (BlockInfo block in ship.Info.Blocks)
        {
            ResourceContainerComponent store = Store(block);
            if (store == null || (store is ResourceContainerInventoryComponent) != battery) continue;
            if (!IsResource(store.ResourceType?.ToString(), resource)) continue;
            Charge charge = store.ReadCharge();
            now += charge.Now;
            max += charge.Max;
        }
        return new Charge(now, max);
    }

    private static bool IsResource(string resource, string name) => resource != null && resource.Contains(name);
}
