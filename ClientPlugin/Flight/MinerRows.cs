using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Localization;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;

namespace ClientPlugin.Flight;

/// <summary>One dialog row. Immutable: made on the server thread, read by the UI thread.</summary>
internal sealed record MinerRow(
    string Tag, string Name, string Status, string Battery, string Hydrogen, string Cargo, bool CargoOver,
    IReadOnlyList<string> Ores, bool CanStart, string MiningOre);

internal static class MinerRows
{
    public static string Battery(GridInfo grid)
    {
        double now = 0, max = 0;
        foreach (var block in grid.Blocks)
        {
            var battery = block.Entity.TryGet<ResourceContainerInventoryComponent>();
            if (battery == null || !IsResource(battery.ResourceType?.ToString(), "Electricity")) continue;
            now += (double)battery.CurrentChargeValue;
            max += (double)battery.MaxChargeValue;
        }
        return Percent(now, max);
    }

    public static string Hydrogen(GridInfo grid)
    {
        double now = 0, max = 0;
        foreach (var block in grid.Blocks)
        {
            if (block.Entity.TryGet<ResourceContainerInventoryComponent>() != null) continue;
            var tank = block.Entity.TryGet<ResourceContainerComponent>();
            if (tank == null || !IsResource(tank.ResourceType?.ToString(), "Hydrogen")) continue;
            now += (double)tank.CurrentChargeValue;
            max += (double)tank.MaxChargeValue;
        }
        return Percent(now, max);
    }

    public static string Cargo(in CargoLoad load) => UiTexts.Current.Cargo(load.Tonnes, load.MaxTonnes);

    /// <summary>From the miner's own detectors and the mother ship's shared ones.</summary>
    public static IReadOnlyList<string> Ores(ShipScan scan, GridInfo grid, OreProbe ore)
    {
        var names = new SortedSet<string>();
        foreach (var finding in OreSources.For(scan, grid, ore))
        {
            var name = OreNames.Short(finding.Deposit.Material?.ToString());
            if (name != null) names.Add(name);
        }
        return names.ToList();
    }

    private static bool IsResource(string resource, string name) => resource != null && resource.Contains(name);

    private static string Percent(double now, double max) =>
        max > 0 ? UiTexts.Current.Percent(100 * now / max) : UiTexts.NoValue;
}
