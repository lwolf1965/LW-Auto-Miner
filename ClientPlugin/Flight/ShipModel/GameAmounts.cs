using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>What an inventory holds and can hold, in kg.</summary>
internal readonly record struct InventoryMass(double Stored, double Capacity);

/// <summary>What one part of a block draws or gives, and its two limits.</summary>
internal readonly record struct NodeFlow(double Now, double AllowedMax, double BlockMax);

/// <summary>
/// Typed readings of the game's amounts. The game keeps them as <see cref="FixedPoint"/>; they become numbers here and
/// nowhere else.
/// </summary>
internal static class GameAmounts
{
    public static InventoryMass Kilograms(this InventoryComponent inventory) =>
        new(Number(inventory.Mass.Current), Number(inventory.Mass.Max));

    public static double Quantity(this ItemStack stack) => Number(stack.Amount);

    public static Charge ReadCharge(this ResourceContainerComponent store) =>
        new(Number(store.CurrentChargeValue), Number(store.MaxChargeValue));

    public static NodeFlow Flow(this in ResourceNodeData data) =>
        new(Number(data.Current), Number(data.CurrentMax), Number(data.TheoreticalMax));

    public static (double Available, double Consumed) Totals(this ResourceDistributorComponent.ResourceStatistics statistics) =>
        (Number(statistics.AvailableResources), Number(statistics.ConsumedResources));

    private static double Number(FixedPoint value) => (double)value;
}
