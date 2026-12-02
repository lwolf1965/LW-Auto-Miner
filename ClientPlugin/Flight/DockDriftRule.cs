namespace ClientPlugin.Flight;

/// <summary>
/// The watch in the wait after the unlock, while nothing steers: a miner that gets this fast cannot hold itself. Pure.
/// </summary>
internal static class DockDriftRule
{
    public const double MaxSpeed = 0.3; // m/s against the mother ship

    public static bool Drifts(double speed) => speed > MaxSpeed;
}
