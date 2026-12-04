using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// An ore marker: the centre of a detector's deposit box. A direction to fly, not proof of ore at that point.
/// <c>BoxSize</c> is on the world axes; the box as it was at Start says how far to drill. <c>FromMother</c>: found by
/// the mother ship's detector.
/// </summary>
internal readonly record struct OreTarget(OreName Name, Vector3D Position, Vector3D BoxSize, string Source,
    bool FromMother = false)
{
    public string Ore => Name.Key;
}

/// <summary>
/// A marker as the dialog lists it. <c>Distance</c> is from the miner, in metres. <c>UsedBy</c>: the name of the
/// miner whose flight works on this deposit or on one whose box overlaps it, else null. <c>Amount</c>: the ore in its
/// box, once counted.
/// </summary>
internal sealed record OrePoint(OreTarget Target, double Distance)
{
    public string UsedBy { get; init; }
    public OreAmount Amount { get; init; }
}

/// <summary>The list of ore markers a miner can fly to. Pure.</summary>
internal static class OrePoints
{
    /// <summary>
    /// Markers of one ore from two detectors this close together are one deposit. Also how far a marker may have moved
    /// and still be the picked one without a warning.
    /// </summary>
    public const double SamePoint = SavePoint.SameMarker;

    /// <summary>A picked marker farther than this from every marker now is gone.</summary>
    public const double PickReach = 2 * SamePoint;

    /// <summary>
    /// Each deposit once, grouped by ore, the nearest first. Of two detectors that see a deposit, the one given first
    /// stays.
    /// </summary>
    public static List<OrePoint> List(IEnumerable<OrePoint> seen)
    {
        List<OrePoint> kept = new();
        foreach (OrePoint point in seen)
        {
            if (!kept.Any(k => SameDeposit(k.Target, point.Target))) kept.Add(point);
        }
        return kept.OrderBy(p => p.Target.Ore, System.StringComparer.Ordinal).ThenBy(p => p.Distance).ToList();
    }

    /// <summary>Two markers of one detector are always two deposits.</summary>
    private static bool SameDeposit(in OreTarget a, in OreTarget b) =>
        a.Ore == b.Ore && a.Source != b.Source && (a.Position - b.Position).Length() <= SamePoint;

    /// <summary>The points, with those marked that another miner works on.</summary>
    public static List<OrePoint> MarkUsed(IEnumerable<OrePoint> points,
        IReadOnlyList<(string Name, OreTarget Target)> held) =>
        points.Select(p => p with { UsedBy = held.FirstOrDefault(h => SameWork(p.Target, h.Target)).Name }).ToList();

    /// <summary>
    /// Also marks the points whose trip from the miner (straight to the deposit box) would pass too near the room of a
    /// miner that works: its line, its deposit box, with the ships' radii and the traffic margin. Pure.
    /// </summary>
    /// <param name="from">The middle of the miner's ship box.</param>
    /// <param name="working">The claims of the other flights that have a deposit box.</param>
    public static List<OrePoint> MarkClashing(IEnumerable<OrePoint> points, Vector3D from, double radius,
        IReadOnlyList<Claim> working) =>
        points.Select(p => p.UsedBy != null || working.Count == 0 ? p : p with { UsedBy = Clash(p.Target, from, radius, working) })
            .ToList();

    /// <summary>The name of the first miner whose room the trip to this deposit would cross, else null.</summary>
    public static string Clash(in OreTarget target, Vector3D from, double radius, IReadOnlyList<Claim> working)
    {
        Claim wanted = new("", "", radius, new[] { from, target.Position }, new WorldBox(target.Position, target.BoxSize));
        return TrafficRules.Blockers(wanted, working).FirstOrDefault()?.Name;
    }

    /// <summary>The same marker, or boxes that overlap, of any ore: the drill lines could cross.</summary>
    public static bool SameWork(in OreTarget a, in OreTarget b) =>
        a.Ore == b.Ore && (a.Position - b.Position).Length() <= SamePoint ||
        TrafficRules.BoxDistance(new WorldBox(a.Position, a.BoxSize), new WorldBox(b.Position, b.BoxSize)) <= 0;

    /// <summary>
    /// Where a next trip goes: the marker of this ore with the most ore, leftovers left out (the rule that also hides
    /// them in the dropdown). The order comes from the amounts the dialog already counted (<paramref name="known"/>),
    /// the biggest first, equal or unknown ones the nearest to the last trip's first. Then they are counted again in
    /// that order, only until one will do: a count is of now, because mining changes the ore. Null: there is none.
    /// </summary>
    public static OrePoint NextTrip(IEnumerable<OrePoint> free, string ore, Vector3D last,
        System.Func<OreTarget, OreAmount> known, System.Func<OreTarget, OreAmount> count, int minimumCells,
        string drillSet = null) =>
        free.Where(p => p.Target.Ore == ore)
            .Select(p => (Point: p, Known: known(p.Target)))
            .Where(p => !p.Known.Hidden(minimumCells))
            .OrderByDescending(p => p.Known.State == OreAmountState.Counted ? p.Known.Tonnes(ore, drillSet) : -1)
            .ThenBy(p => (p.Point.Target.Position - last).Length())
            .Select(p => p.Point with { Amount = count(p.Point.Target) })
            .FirstOrDefault(p => !p.Amount.Hidden(minimumCells));

    /// <summary>
    /// The order of the dropdown once amounts are known: grouped by ore, inside a group the best trip first. A trip
    /// gains tonnes per distance, but never more than the miner may carry (<paramref name="cargoLimitKg"/>, null or 0:
    /// no limit known). Markers with no known amount come last, the nearest first.
    /// </summary>
    public static List<OrePoint> ByEfficiency(IEnumerable<OrePoint> points, double? cargoLimitKg) =>
        points.OrderBy(p => p.Target.Ore, System.StringComparer.Ordinal)
            .ThenByDescending(p => Efficiency(p, cargoLimitKg))
            .ThenBy(p => p.Distance)
            .ToList();

    /// <summary>Tonnes gained per metre of distance; -1 while the amount is not known.</summary>
    public static double Efficiency(OrePoint point, double? cargoLimitKg)
    {
        if (point.Amount.State != OreAmountState.Counted) return -1;
        double tonnes = point.Amount.Tonnes(point.Target.Ore);
        if (cargoLimitKg is > 0) tonnes = System.Math.Min(tonnes, cargoLimitKg.Value / 1000);
        return tonnes / System.Math.Max(point.Distance, 1);
    }

    /// <summary>The marker of this ore nearest to a position, or null if none is within <paramref name="reach"/>.</summary>
    public static OrePoint Closest(IEnumerable<OrePoint> points, string ore, Vector3D position,
        double reach = double.MaxValue) =>
        points.Where(p => p.Target.Ore == ore && (p.Target.Position - position).Length() <= reach)
            .OrderBy(p => (p.Target.Position - position).Length())
            .FirstOrDefault();
}
