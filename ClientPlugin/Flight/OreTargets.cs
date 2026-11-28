using ClientPlugin.Probe;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// An ore marker: the centre of a detector's deposit box. A direction to fly, not proof of ore at that point.
/// <c>BoxSize</c> is on the world axes; the box as it was at Start says how far to drill.
/// </summary>
internal readonly record struct OreTarget(OreName Name, Vector3D Position, Vector3D BoxSize, string Source)
{
    public string Ore => Name.Key;
}

internal static class OreTargets
{
    public static OreTarget? Nearest(ShipScan scan, GridInfo miner, OreProbe probe, string ore, Vector3D from)
    {
        OreTarget? nearest = null;
        var best = double.MaxValue;
        foreach (var finding in OreSources.For(scan, miner, probe))
        {
            if (OreNames.Short(finding.Deposit.Material?.ToString()) != ore) continue;
            var centre = finding.Deposit.Bounds.Center;
            var distance = Vector3D.Distance(from, centre);
            if (distance >= best) continue;
            best = distance;
            nearest = new OreTarget(new OreName(ore, OreLabels.For(finding.Deposit.Material, ore)), centre, finding.Deposit.Bounds.Size, finding.Source);
        }
        return nearest;
    }
}
