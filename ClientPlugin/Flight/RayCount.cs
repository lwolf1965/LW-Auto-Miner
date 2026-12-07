using System;

namespace ClientPlugin.Flight;

/// <summary>How many look-ahead rays cross one side of the ship box. Pure.</summary>
internal static class RayCount
{
    /// <summary>Rays at most this far apart in the full look (6 Dec: a small stone slipped between 3 x 3 rays of a wide miner).</summary>
    public const float Spacing = 2f;
    public const int Least = 3, Most = 7;

    /// <summary>3 for the quick look and for a small ship; more for a wide one, spaced by at most <see cref="Spacing"/>.</summary>
    public static int Across(float halfWidth, bool full) =>
        full ? Math.Clamp((int)MathF.Ceiling(halfWidth * 2 * 0.95f / Spacing) + 1, Least, Most) : Least;
}
