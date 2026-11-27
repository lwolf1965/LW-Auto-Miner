using System;

namespace ClientPlugin.Flight;

internal enum ShipDirection { Forward, Back, Left, Right, Up, Down }

/// <summary>Normal thrust of a ship in newtons, in all six grid directions.</summary>
internal readonly record struct ShipThrust(double Forward, double Backward, double Left, double Right, double Up, double Down)
{
    private const double MinimumThrust = 1; // N; less than this counts as none (guards against rounding leftovers)

    public double Weakest => Math.Min(Math.Min(Math.Min(Forward, Backward), Math.Min(Left, Right)), Math.Min(Up, Down));

    public ShipDirection? FirstMissingDirection =>
        Forward < MinimumThrust ? ShipDirection.Forward :
        Backward < MinimumThrust ? ShipDirection.Back :
        Left < MinimumThrust ? ShipDirection.Left :
        Right < MinimumThrust ? ShipDirection.Right :
        Up < MinimumThrust ? ShipDirection.Up :
        Down < MinimumThrust ? ShipDirection.Down : null;
}

/// <summary>
/// Cargo against its maximum (the smaller of the thrust limit and the storage space) in whole tonnes: cargo rounded up,
/// maximum down, so the dialog and the start check always agree. No maximum: unknown.
/// </summary>
internal readonly record struct CargoLoad(double CargoMass, double? MaxMass)
{
    private const double KilogramsPerTonne = 1000;

    public double Tonnes => Math.Ceiling(CargoMass / KilogramsPerTonne);
    public double? MaxTonnes => MaxMass is { } max ? Math.Floor(max / KilogramsPerTonne) : null;
    public bool OverMax => MaxTonnes is { } max && Tonnes > max;
    public bool Full => MaxTonnes is { } max && Tonnes >= max;
}

/// <summary>
/// How heavy a ship may be and still start from rest: the game zeroes each WORLD velocity axis below MinSpeed after a
/// thrust step, so one full step must lift at least one axis over it. A start limit only, not a promise for the whole
/// flight.
/// </summary>
internal static class LoadLimits
{
    /// <summary>Safety margin: 10% below the start limit.</summary>
    public const double SafeShare = 0.9;

    /// <summary>1 / square root of 3: the smallest possible largest part of a direction on the world axes.</summary>
    private static readonly double WorstAnglePart = 1 / Math.Sqrt(3);

    public static double StartAcceleration(double minSpeed) => minSpeed / FlightLimits.SimulationStep;

    /// <summary>For the weakest direction at the worst angle to the world.</summary>
    public static double MaxMassAnyAngle(in ShipThrust thrust, double minSpeed) =>
        thrust.Weakest * WorstAnglePart / StartAcceleration(minSpeed);

    /// <summary>The safe total weight minus the ship without cargo, never below 0.</summary>
    public static double MaxCargo(double maxMassAnyAngle, double totalMass, double cargoMass) =>
        Math.Max(0, SafeShare * maxMassAnyAngle - (totalMass - cargoMass));

    public static double MaxMass(double thrust, double largestWorldPart, double minSpeed) =>
        thrust * largestWorldPart / StartAcceleration(minSpeed);
}
