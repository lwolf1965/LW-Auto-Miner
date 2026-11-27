using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Localization;

namespace ClientPlugin.Ui;

/// <summary>
/// The ore a miner's dropdown shows: the one being mined, else the one picked last, else (or if that is not detected
/// now) the first.
/// </summary>
internal static class OreChoice
{
    public const string None = UiTexts.NoValue;

    public static (IReadOnlyList<string> Items, int Index) For(IReadOnlyList<string> detected, string mining, string picked)
    {
        var items = detected.ToList();
        if (mining != null && !items.Contains(mining)) items.Add(mining);
        if (items.Count == 0) items.Add(None);
        var index = items.IndexOf(mining ?? picked);
        return (items, index < 0 ? 0 : index);
    }
}
