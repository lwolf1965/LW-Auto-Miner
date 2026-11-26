using System;

namespace ClientPlugin.Flight;

/// <summary>Normal thrust of a ship in newtons, in all six grid directions.</summary>
internal readonly record struct ShipThrust(double Forward, double Backward, double Left, double Right, double Up, double Down)
{
    private const double MinimumThrust = 1; // N; less than this counts as none (guards against rounding leftovers)

    public double Weakest => Math.Min(Math.Min(Math.Min(Forward, Backward), Math.Min(Left, Right)), Math.Min(Up, Down));

    /// <summary>The first direction the ship cannot push itself in, or null when all six have thrust.</summary>
    public string FirstMissingDirection =>
        Forward < MinimumThrust ? "forward" :
        Backward < MinimumThrust ? "back" :
        Left < MinimumThrust ? "left" :
        Right < MinimumThrust ? "right" :
        Up < MinimumThrust ? "up" :
        Down < MinimumThrust ? "down" : null;
}

/// <summary>
/// A ship's cargo against its maximum (the smaller of the thrust limit and the storage space),
/// in whole tonnes: cargo rounded up and maximum rounded down, so what the
/// dialog shows and what the start check refuses always agree. No maximum means it could not be worked out.
/// </summary>
internal readonly record struct CargoLoad(double CargoMass, double? MaxMass)
{
    private const double KilogramsPerTonne = 1000;

    public double Tonnes => Math.Ceiling(CargoMass / KilogramsPerTonne);
    public double? MaxTonnes => MaxMass is { } max ? Math.Floor(max / KilogramsPerTonne) : null;
    public bool OverMax => MaxTonnes is { } max && Tonnes > max;
}

/// <summary>
/// How heavy a ship may be and still start from rest. The game sets each WORLD velocity axis to 0 while it is below
/// MinSpeed after a thrust step, so one step of full thrust must put at least one world axis over that limit.
/// Pure maths (no game types). These are start limits only, not a promise that the whole flight works.
/// </summary>
internal static class LoadLimits
{
    /// <summary>Safety margin (Lone, option B): the total weight stays 10% below the start limit.</summary>
    public const double SafeShare = 0.9;

    /// <summary>The smallest possible largest part of a direction on the three world axes: 1 / square root of 3.</summary>
    private static readonly double WorstAnglePart = 1 / Math.Sqrt(3);

    /// <summary>Acceleration one world axis needs so that a ship at rest starts to move.</summary>
    public static double StartAcceleration(double minSpeed) => minSpeed / FlightLimits.SimulationStep;

    /// <summary>Highest total mass that can start with its weakest direction, at the worst angle to the world.</summary>
    public static double MaxMassAnyAngle(in ShipThrust thrust, double minSpeed) =>
        thrust.Weakest * WorstAnglePart / StartAcceleration(minSpeed);

    /// <summary>
    /// Most cargo to carry: the safe total weight minus the ship weight (total weight minus cargo weight). Never below 0.
    /// </summary>
    public static double MaxCargo(double maxMassAnyAngle, double totalMass, double cargoMass) =>
        Math.Max(0, SafeShare * maxMassAnyAngle - (totalMass - cargoMass));

    /// <summary>Highest total mass that can start with this thrust and a direction whose largest world part is given.</summary>
    public static double MaxMass(double thrust, double largestWorldPart, double minSpeed) =>
        thrust * largestWorldPart / StartAcceleration(minSpeed);
}
