using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>Ids of the grids that were a miner's home: this session, and in the saved flights. Pure, no game types.</summary>
internal static class HomeIds
{
    private static readonly HashSet<string> Known = new();

    /// <summary>Keeps a grid id as a home. Null is ignored.</summary>
    public static void Know(string id)
    {
        if (id != null) Known.Add(id);
    }

    public static bool IsKnown(string id) => Known.Contains(id);
}
