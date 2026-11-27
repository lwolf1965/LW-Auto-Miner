namespace ClientPlugin.Flight;

internal enum WayHomeWait { NoSignal, MotherMoving, Settling, Ready }

/// <summary>
/// The way home may start with a link to the mother ship, after she has been still for <see
/// cref="MiningScenario.MotherStillSeconds"/> in a row.
/// </summary>
internal sealed class WayHomeWatch
{
    private double still;

    public WayHomeWait Update(bool linked, double motherSpeed, double dt)
    {
        if (!linked || !(motherSpeed <= FlightLimits.MaxMotherSpeed))
        {
            still = 0;
            return linked ? WayHomeWait.MotherMoving : WayHomeWait.NoSignal;
        }
        still += dt;
        return still >= MiningScenario.MotherStillSeconds ? WayHomeWait.Ready : WayHomeWait.Settling;
    }
}
