using System;

namespace ClientPlugin.Flight;

/// <summary>What a miner needs to fly with its own power, and what its own power can give, both in kW.</summary>
internal readonly record struct FlightPower(double Need, double Supply)
{
    /// <summary>kW: rounding of the game's amounts.</summary>
    private const double Rounding = 0.5;

    public bool Enough => Supply + Rounding >= Need;
}

/// <summary>
/// Adds up <see cref="FlightPower"/> from the blocks of a miner. A working thruster draws its full rating, however
/// little thrust it gives. In gravity thrusters of all three grid axes work at once, but not both ways of one axis. So
/// the need is the larger way of each axis, plus all other blocks. Pure.
/// </summary>
internal sealed class FlightPowerSum
{
    /// <summary>Six thrust directions in the game's order: two ways for each of three axes.</summary>
    private readonly double[] thrusters = new double[6];

    private double others, supply;

    /// <param name="direction">The game's direction number, 0 to 5; 0 and 1 are one axis, and so on.</param>
    public void AddThruster(int direction, double kilowatts) => thrusters[direction] += kilowatts;

    /// <summary>A block that is no thruster and no battery.</summary>
    public void AddOther(double kilowatts) => others += kilowatts;

    /// <summary>A block of the miner that gives power.</summary>
    public void AddSupply(double kilowatts) => supply += kilowatts;

    public FlightPower Total => new(Larger(0) + Larger(2) + Larger(4) + others, supply);

    private double Larger(int first) => Math.Max(thrusters[first], thrusters[first + 1]);

    /// <summary>For the log.</summary>
    public string Describe() => FormattableString.Invariant(
        $"need={Total.Need:0.#} kW supply={supply:0.#} kW (thrusters by axis, kW: {thrusters[0]:0.#}/{thrusters[1]:0.#}, {thrusters[2]:0.#}/{thrusters[3]:0.#}, {thrusters[4]:0.#}/{thrusters[5]:0.#}; other blocks {others:0.#}){(Total.Enough ? "" : " LOW POWER")}");
}
