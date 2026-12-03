using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClientPlugin.Flight;

/// <summary>Log text for what a trip added to the cargo, per item.</summary>
internal static class TripItems
{
    /// <summary>"Ice 28800, Gold 22 (share 0.1%)": what the trip added per item, biggest first, with its share.</summary>
    public static string GainedItems(IReadOnlyDictionary<string, double> before, IReadOnlyDictionary<string, double> after)
    {
        List<(string Name, double Gain)> gains = after
            .Select(a => (a.Key, a.Value - before.GetValueOrDefault(a.Key)))
            .Where(g => Math.Abs(g.Item2) > 0.0001)
            .OrderByDescending(g => g.Item2).ToList();
        double total = gains.Where(g => g.Gain > 0).Sum(g => g.Gain);
        if (gains.Count == 0) return "none";
        return string.Join(", ", gains.Select(g => string.Create(CultureInfo.InvariantCulture,
            $"{g.Name} {g.Gain:0.#} ({(total > 0 ? g.Gain / total * 100 : 0):0.#}%)")));
    }
}
