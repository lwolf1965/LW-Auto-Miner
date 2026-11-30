namespace ClientPlugin.Flight;

/// <summary>
/// Looks once, a short time after the disconnect: a miner still next to its docked point is held by something. Pure.
/// </summary>
internal sealed class NotMovingRule
{
    public const double Seconds = 5;
    public const double Distance = 0.5; // m from the docked point, measured from the mother ship

    private double seconds;

    /// <summary>The check has been made.</summary>
    public bool Looked { get; private set; }

    /// <summary>True once at most: <paramref name="moved"/> is too small when the time is up.</summary>
    public bool Held(double dt, double moved)
    {
        if (Looked) return false;
        seconds += dt;
        if (seconds < Seconds) return false;
        Looked = true;
        return moved < Distance;
    }
}
