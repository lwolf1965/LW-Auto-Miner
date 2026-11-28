using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using ClientPlugin.Localization;

namespace ClientPlugin.Ui;

/// <summary>
/// The ore a miner's dropdown shows: the one being mined, else the one picked last, else (or if that is not detected
/// now) the first.
/// </summary>
internal static class OreChoice
{
    public static readonly OreName None = new(UiTexts.NoValue, UiTexts.NoValue);

    public static (IReadOnlyList<OreName> Items, int Index) For(IReadOnlyList<OreName> detected, OreName mining, string pickedKey)
    {
        var items = detected.ToList();
        if (mining != null && items.All(i => i.Key != mining.Key)) items.Add(mining);
        if (items.Count == 0) items.Add(None);
        var key = mining?.Key ?? pickedKey;
        var index = items.FindIndex(i => i.Key == key);
        return (items, index < 0 ? 0 : index);
    }
}
