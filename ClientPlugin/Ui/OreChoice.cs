using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using ClientPlugin.Localization;

namespace ClientPlugin.Ui;

/// <summary>A line of the ore dropdown. <c>Point</c> is null when no ore is detected.</summary>
internal sealed record OreItem(string Text, OrePoint Point)
{
    /// <summary>Another miner works on it: shown in another colour, no text for it, and it cannot be started.</summary>
    public bool Used => Point?.UsedBy != null;
}

/// <summary>
/// What a miner's ore dropdown shows and selects: the marker being mined, else the one picked last, else (or if that
/// ore is not detected now) the first that no other miner works on.
/// </summary>
internal static class OreChoice
{
    public static readonly OreItem None = new(UiTexts.NoValue, null);

    public static (IReadOnlyList<OreItem> Items, int Index) For(IReadOnlyList<OrePoint> detected, OrePoint mining,
        OreTarget? picked)
    {
        List<OrePoint> points = detected.ToList();
        OrePoint wanted = null;
        if (mining != null)
        {
            wanted = OrePoints.Closest(points, mining.Target.Ore, mining.Target.Position, OrePoints.SamePoint);
            if (wanted == null) points.Add(wanted = mining);
        }
        else if (picked is { } last)
        {
            wanted = OrePoints.Closest(points, last.Ore, last.Position);
        }
        List<OreItem> items = points.Select(Item).ToList();
        if (items.Count == 0) items.Add(None);
        wanted ??= points.FirstOrDefault(p => p.UsedBy == null);
        int index = points.IndexOf(wanted);
        return (items, index < 0 ? 0 : index);
    }

    private static OreItem Item(OrePoint point)
    {
        UiTexts texts = UiTexts.Current;
        string row = texts.OreRow(point.Target.Name.Label, point.Distance, Amount(texts, point));
        return new OreItem(row, point);
    }

    /// <summary>An empty marker is only listed while a flight mines it.</summary>
    private static string Amount(UiTexts texts, OrePoint point) => point.Amount.State switch
    {
        OreAmountState.Waiting => texts.OreNotCounted,
        OreAmountState.Counted => texts.OreTonnes(point.Amount.Tonnes(point.Target.Ore)),
        OreAmountState.Empty => texts.OreTonnes(0),
        _ => texts.OreUnreadable,
    };
}
