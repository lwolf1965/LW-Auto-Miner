namespace ClientPlugin.Flight;

/// <summary>
/// Tells a cargo that is full by space from one that is full by weight: the mass limit is not reached, yet the drills
/// in collect mode bring nothing in for a time (4 Dec: M5 with 3,176 of 3,228 t of ice stood still for six minutes in
/// stuck handling). Pure.
/// 9 Dec: M1 left at 42 of 78 t because a thin ore gave under 200 kg in 30 s, which the old 0.5 share took for "full";
/// a hold that is a tenth from the limit is not full by space.
/// </summary>
internal sealed class CargoStall
{
    /// <summary>Collecting without this gain for this long, with this much of the limit in the hold, is full.</summary>
    public const double Seconds = 30, MinGainKg = 200, MinShare = 0.9;

    private double markKg, seconds;
    private bool marked;

    /// <param name="elapsed">Seconds since the last call, while the drills collect.</param>
    public bool Full(CargoLoad load, double elapsed)
    {
        if (!marked || load.CargoMass - markKg >= MinGainKg)
        {
            (markKg, seconds, marked) = (load.CargoMass, 0, true);
            return false;
        }
        seconds += elapsed;
        return seconds >= Seconds && load.MaxMass is { } max && load.CargoMass >= MinShare * max;
    }
}
