namespace ClientPlugin.Flight;

/// <summary>The ore name inside a material's definition text (no game types).</summary>
internal static class OreNames
{
    public static string Short(string material)
    {
        if (string.IsNullOrEmpty(material)) return null;
        // Definition texts look like "guid : folder\folder\Name.def".
        var start = material.LastIndexOfAny(new[] { '\\', '/' }) + 1;
        var name = material.Substring(start);
        return name.EndsWith(".def") ? name[..^4] : name;
    }
}
