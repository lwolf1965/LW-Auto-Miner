using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;

namespace ClientPlugin.Flight;

/// <summary>One miner as the dialog shows it. Immutable: made on the server thread, read by the UI thread.</summary>
internal sealed record MinerRow(
    string Tag, string Name, string Status, string Battery, string Hydrogen, string Cargo, bool CargoOver,
    IReadOnlyList<string> Ores, bool CanStart);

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

    /// <summary>"cargo now / safe maximum", in tonnes (Lone, layout 2). The maximum is a dash if it cannot be worked out.</summary>
    public static string Cargo(in CargoLoad load) =>
        $"{load.Tonnes:0} / {load.MaxTonnes?.ToString("0") ?? "–"} t";

    /// <summary>Ore names the miner can use now: from its own detectors and the mother ship's shared ones.</summary>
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

    private static string Percent(double now, double max) => max > 0 ? $"{100 * now / max:0}%" : "–";
}
