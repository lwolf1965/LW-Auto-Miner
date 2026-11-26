using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClientPlugin.Probe;

/// <summary>The name tags that tell the plugin which grid is what (no game types).</summary>
internal static class NameTags
{
    /// <summary>A grid whose name, or one of whose block names, contains one of these is a mother ship.</summary>
    public static readonly string[] Mother = { "[Big dady]", "[I a Mama]" };

    /// <summary>A grid whose name, or one of whose block names, contains [M1], [M2] ... is a miner.</summary>
    private static readonly Regex MinerPattern = new(@"\[M\d+\]", RegexOptions.IgnoreCase);

    public static bool IsMother(string name) =>
        Mother.Any(tag => name.Contains(tag, StringComparison.OrdinalIgnoreCase));

    /// <summary>The first miner tag in the names, in upper case, or null.</summary>
    public static string FindMiner(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            var match = MinerPattern.Match(name);
            if (match.Success) return match.Value.ToUpperInvariant();
        }
        return null;
    }
}
