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

    private static readonly HashSet<string> KnownNames = new();

    /// <summary>
    /// Keeps a grid name as a home's name. A grid id is new after every game start (11 Dec: 6369, 7600, 7416 in one day), so
    /// after a restart the name is all that is left to know the home by. Null is ignored.
    /// </summary>
    public static void KnowName(string name)
    {
        if (!string.IsNullOrEmpty(name)) KnownNames.Add(name);
    }

    public static bool IsKnownName(string name) => name != null && KnownNames.Contains(name);

    /// <summary>A world was loaded: the names of the last world are not homes of this one.</summary>
    public static void ForgetNames() => KnownNames.Clear();
}
