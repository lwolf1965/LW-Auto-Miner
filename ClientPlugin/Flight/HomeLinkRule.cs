namespace ClientPlugin.Flight;

internal enum HomeLinkVerdict { Wait, Held, Lost }

/// <summary>
/// The check after the unlock, before the miner leaves the connector. In the dock the miner may be what powers its
/// home, so the antenna link there proves nothing.
/// </summary>
internal sealed class HomeLinkRule
{
    public const double HoldSeconds = 5; // unlocked this long, with the link on at the end
    public const double LostSeconds = 2; // without a link this long: it is lost

    private double held, off;

    /// <summary>The miner is not free yet, or no longer: the check starts again.</summary>
    public void Reset() => held = off = 0;

    public HomeLinkVerdict Update(bool linked, double dt)
    {
        held += dt;
        off = linked ? 0 : off + dt;
        if (off >= LostSeconds) return HomeLinkVerdict.Lost;
        return held >= HoldSeconds && linked ? HomeLinkVerdict.Held : HomeLinkVerdict.Wait;
    }
}
