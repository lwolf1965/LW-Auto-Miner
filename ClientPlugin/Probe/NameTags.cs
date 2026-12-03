using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClientPlugin.Probe;

/// <summary>The name tags that tell which grid is what.</summary>
internal static class NameTags
{
    /// <summary>The old joke tags, still accepted so worlds that use them go on working.</summary>
    private static readonly string[] OldMother = { "[Big dady]", "[I a Mama]" };

    /// <summary>
    /// A grid whose name, or one of whose block names, has [Base 0001] or [Mother Alpha] (any one word or number, as
    /// the id; or none) is a home for miners: a base on the ground or a ship that travels. Lone 3 Dec.
    /// </summary>
    private static readonly Regex HomePattern = new(@"\[(?:Base|Mother)(?:\s+[^\s\]]+)?\]", RegexOptions.IgnoreCase);

    /// <summary>For the log: what to write in a name.</summary>
    public const string HomeTagHelp = "[Base 0001] or [Mother Alpha]";

    /// <summary>A grid whose name, or one of whose block names, contains [M1], [M2] ... is a miner.</summary>
    private static readonly Regex MinerPattern = new(@"\[M\d+\]", RegexOptions.IgnoreCase);

    /// <summary>A light block of a miner with this in its name shows what the miner is doing.</summary>
    public const string StatusLight = "[AM STAT]";

    public static bool IsStatusLight(string name) => name.Contains(StatusLight, StringComparison.OrdinalIgnoreCase);

    public static bool IsMother(string name) =>
        HomePattern.IsMatch(name) || OldMother.Any(tag => name.Contains(tag, StringComparison.OrdinalIgnoreCase));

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
