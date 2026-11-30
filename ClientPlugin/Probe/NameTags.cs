using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClientPlugin.Probe;

/// <summary>The name tags that tell which grid is what.</summary>
internal static class NameTags
{
    /// <summary>A grid whose name, or one of whose block names, contains one of these is a mother ship.</summary>
    public static readonly string[] Mother = { "[Big dady]", "[I a Mama]" };

    /// <summary>A grid whose name, or one of whose block names, contains [M1], [M2] ... is a miner.</summary>
    private static readonly Regex MinerPattern = new(@"\[M\d+\]", RegexOptions.IgnoreCase);

    /// <summary>A light block of a miner with this in its name shows what the miner is doing.</summary>
    public const string StatusLight = "[AM STAT]";

    public static bool IsStatusLight(string name) => name.Contains(StatusLight, StringComparison.OrdinalIgnoreCase);

    public static bool IsMother(string name) =>
        Mother.Any(tag => name.Contains(tag, StringComparison.OrdinalIgnoreCase));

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
