using System;

namespace ClientPlugin.Flight;

/// <summary>A time the mother ship's speed read above the limit too briefly to count.</summary>
internal readonly record struct IgnoredBurst(double Seconds, double Peak);

/// <summary>
/// The mother ship's speed reading can jump above the limit for single frames while she stays where she is. She counts
/// as moving only after <see cref="MiningScenario.MotherMovingSeconds"/> above the limit without a break.
/// </summary>
internal sealed class MotherMotion
{
    private double above, peak;

    /// <summary>The speed the flight goes by: the reading itself, but not above the limit before it counts.</summary>
    public double Counted(double speed, double dt, out IgnoredBurst? ignored)
    {
        ignored = null;
        if (speed <= FlightLimits.MaxMotherSpeed)
        {
            if (above > 0 && above < MiningScenario.MotherMovingSeconds) ignored = new IgnoredBurst(above, peak);
            above = peak = 0;
            return speed;
        }
        above += dt;
        peak = Math.Max(peak, speed);
        // A reading that is not a number is passed on at once: the flight's own checks stop on it.
        if (!double.IsFinite(speed)) return speed;
        return above >= MiningScenario.MotherMovingSeconds ? speed : FlightLimits.MaxMotherSpeed;
    }
}
