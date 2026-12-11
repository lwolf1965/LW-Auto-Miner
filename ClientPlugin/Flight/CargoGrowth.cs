using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>
/// Stops the drilling before the hold is full when the cargo grows so fast that it would pass the limit before the
/// drills stop (a mod that multiplies the ore flow, or a drill that brings in a lot at once). The cargo is looked at
/// every 0.5 s, then the leg brakes, and ore still comes in meanwhile: <see cref="ReserveSeconds"/> of the growth is
/// kept free. The rate is the gain over the last <see cref="WindowSeconds"/>. Pure.
/// </summary>
internal sealed class CargoGrowth
{
    public const double ReserveSeconds = 1.5; // the next look (0.5 s), the braking and the ore that is still on its way; the cargo limit is 10% below the start limit already
    public const double WindowSeconds = 4;
    public const double MinSpanSeconds = 1;   // a rate from less than this is not trusted

    private readonly Queue<(double Time, double Kg)> samples = new();
    private double time;

    /// <summary>The cargo gain in kg/s over the window; 0 until there is enough of it.</summary>
    public double RateKgPerSecond { get; private set; }

    /// <param name="elapsed">Seconds since the last call.</param>
    /// <returns>True when the cargo plus the growth of <see cref="ReserveSeconds"/> reaches the maximum.</returns>
    public bool FullSoon(CargoLoad load, double elapsed)
    {
        time += elapsed;
        samples.Enqueue((time, load.CargoMass));
        while (samples.Count > 2 && time - samples.Peek().Time > WindowSeconds) samples.Dequeue();
        (double firstTime, double firstKg) = samples.Peek();
        double span = time - firstTime;
        RateKgPerSecond = span >= MinSpanSeconds ? System.Math.Max(0, (load.CargoMass - firstKg) / span) : 0;
        return load.MaxMass is { } max && RateKgPerSecond > 0 && load.CargoMass + RateKgPerSecond * ReserveSeconds >= max;
    }
}
