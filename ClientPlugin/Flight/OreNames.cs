using System;

namespace ClientPlugin.Flight;

/// <summary>An ore as the code knows it (<c>Key</c>, the definition name) and as the player sees it.</summary>
internal sealed record OreName(string Key, string Label)
{
    public override string ToString() => Label; // what the dropdown shows
}

/// <summary>The ore name inside a material's definition text (no game types).</summary>
internal static class OreNames
{
    /// <summary>
    /// Whether a voxel material name is an ore. The names seen in game end in "Ore", except silicon; rock is
    /// "AsteroidRocks01" and so on.
    /// </summary>
    public static bool IsOre(string name) =>
        name != null && (name.EndsWith("Ore", StringComparison.Ordinal) || name == "Silicon");

    public static string Short(string material)
    {
        if (string.IsNullOrEmpty(material)) return null;
        // Definition texts look like "guid : folder\folder\Name.def".
        int start = material.LastIndexOfAny(new[] { '\\', '/' }) + 1;
        string name = material.Substring(start);
        return name.EndsWith(".def", StringComparison.Ordinal) ? name[..^4] : name;
    }
}
