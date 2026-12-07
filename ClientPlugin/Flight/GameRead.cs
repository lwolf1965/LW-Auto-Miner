using System;

namespace ClientPlugin.Flight;

/// <summary>
/// Reads from the game that can fail while the game is loading or removing an entity (7 Dec, game 4.1.1.84:
/// GetWorldTransform threw NullReference for a grid right after a world load). The plugin has no way to ask first.
/// </summary>
internal static class GameRead
{
    /// <summary>The value, or false when the game had nothing to give yet. Only NullReference is taken as that.</summary>
    public static bool Try<T>(Func<T> read, out T value)
    {
        try
        {
            value = read();
            return true;
        }
        catch (NullReferenceException)
        {
            value = default;
            return false;
        }
    }
}
