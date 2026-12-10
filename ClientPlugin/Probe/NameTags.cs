using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClientPlugin.Probe;

/// <summary>The name tags of miners. A home has no tag: it is the grid a miner is docked on.</summary>
internal static class NameTags
{
    /// <summary>A grid whose name, or one of whose block names, contains [M1], [M2] ... is a miner.</summary>
    private static readonly Regex MinerPattern = new(@"\[M\d+\]", RegexOptions.IgnoreCase);

    /// <summary>A light block of a miner with this in its name shows what the miner is doing.</summary>
    public const string StatusLight = "[AM STAT]";

    public static bool IsStatusLight(string name) => name.Contains(StatusLight, StringComparison.OrdinalIgnoreCase);

    /// <summary>In upper case.</summary>
    public static string FindMiner(IEnumerable<string> names)
    {
        foreach (string name in names)
        {
            Match match = MinerPattern.Match(name);
            if (match.Success) return match.Value.ToUpperInvariant();
        }
        return null;
    }
}
