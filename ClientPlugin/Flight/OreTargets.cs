using System.Collections.Generic;
using ClientPlugin.Probe;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal static class OreTargets
{
    /// <summary>
    /// What <see cref="OrePoints.List"/> makes of all detectors, the miner's own first. Distances are from the middle of
    /// the ship box.
    /// </summary>
    public static IReadOnlyList<OrePoint> List(ShipScan scan, GridInfo miner, OreProbe probe) =>
        OrePoints.List(Seen(scan, miner, probe));

    /// <summary>Every marker of every detector, one deposit more than once where two see it.</summary>
    public static IEnumerable<OrePoint> Seen(ShipScan scan, GridInfo miner, OreProbe probe)
    {
        Vector3D from = ShipAccess.BoxCentre(miner.Grid);
        Dictionary<string, OreName> names = new();
        foreach (OreFinding finding in OreSources.For(scan, miner, probe))
        {
            string key = OreNames.Short(finding.Deposit.Material?.ToString());
            if (key == null) continue;
            if (!names.TryGetValue(key, out OreName name))
                names.Add(key, name = new OreName(key, OreLabels.For(finding.Deposit.Material, key)));
            Vector3D centre = finding.Deposit.Bounds.Center;
            OreTarget target = new(name, centre, finding.Deposit.Bounds.Size, finding.Source, finding.FromMother);
            yield return new OrePoint(target, Vector3D.Distance(from, centre));
        }
    }
}
