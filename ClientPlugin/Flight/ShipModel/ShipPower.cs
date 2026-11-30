using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;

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
