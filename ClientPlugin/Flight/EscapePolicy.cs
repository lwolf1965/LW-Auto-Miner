namespace ClientPlugin.Flight;

/// <summary>
/// Picks the way out when drilling is stuck: the escape methods in order, each a number of times at one spot, then only
/// going back. A stall at least <c>sameSpot</c> metres beyond the first one of a spot starts a new spot.
/// </summary>
internal sealed class EscapePolicy
{
    public const int GoBack = -1;

    private readonly double sameSpot;
    private readonly int[] triesPerMethod;
    private double? anchor;

    /// <param name="sameSpot">Less new progress than this is the same spot, in m.</param>
    /// <param name="triesPerMethod">For each escape method in order, how often it is tried at one spot.</param>
    public EscapePolicy(double sameSpot, params int[] triesPerMethod)
    {
        this.sameSpot = sameSpot;
        this.triesPerMethod = triesPerMethod;
    }

    public int StallsHere { get; private set; }

    /// <summary>The index of the method to try for a stall at <paramref name="depth"/>, or <see cref="GoBack"/>.</summary>
    public int Next(double depth)
    {
        if (anchor is not { } first || depth >= first + sameSpot)
        {
            anchor = depth;
            StallsHere = 0;
        }
        int left = ++StallsHere;
        for (int method = 0; method < triesPerMethod.Length; method++)
        {
            if (left <= triesPerMethod[method]) return method;
            left -= triesPerMethod[method];
        }
        return GoBack;
    }
}
