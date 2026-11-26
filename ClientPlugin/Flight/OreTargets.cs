using ClientPlugin.Probe;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// An ore marker: the centre of a deposit box reported by a detector (see <see cref="OreSources"/>). It is a
/// direction to fly, not proof that there is ore at that point (Lone).
/// </summary>
internal readonly record struct OreTarget(string Ore, Vector3D Position, string Source);

internal static class OreTargets
{
    /// <summary>The nearest marker of the named ore that the miner can use now, or null.</summary>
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
            nearest = new OreTarget(ore, centre, finding.Source);
        }
        return nearest;
    }
}
