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

    /// <summary>The same marker, or boxes that overlap, of any ore: the drill lines could cross.</summary>
    public static bool SameWork(in OreTarget a, in OreTarget b) =>
        a.Ore == b.Ore && (a.Position - b.Position).Length() <= SamePoint ||
        TrafficRules.BoxDistance(new WorldBox(a.Position, a.BoxSize), new WorldBox(b.Position, b.BoxSize)) <= 0;

    /// <summary>
    /// Where a next trip goes: the marker of this ore nearest to the last trip's, leftovers left out (the rule that
    /// also hides them in the dropdown). Markers are counted nearest first, only until one will do: a count is of now,
    /// because mining changes the ore. Null: there is none.
    /// </summary>
    public static OrePoint NextTrip(IEnumerable<OrePoint> free, string ore, Vector3D last,
        System.Func<OreTarget, OreAmount> count, int minimumCells) =>
        free.Where(p => p.Target.Ore == ore)
            .OrderBy(p => (p.Target.Position - last).Length())
            .Select(p => p with { Amount = count(p.Target) })
            .FirstOrDefault(p => !p.Amount.Hidden(minimumCells));

    /// <summary>The marker of this ore nearest to a position, or null if none is within <paramref name="reach"/>.</summary>
    public static OrePoint Closest(IEnumerable<OrePoint> points, string ore, Vector3D position,
        double reach = double.MaxValue) =>
        points.Where(p => p.Target.Ore == ore && (p.Target.Position - position).Length() <= reach)
            .OrderBy(p => (p.Target.Position - position).Length())
            .FirstOrDefault();
}
