using System;

namespace ClientPlugin.Flight;

/// <summary>What moves the ship: thrust, total mass and the game's thrust cut-off speed.</summary>
internal readonly record struct CargoDrive(ShipThrust Thrust, double Mass, double MinSpeed);

/// <summary>One reading, in kg. <c>Drive</c> is null when thrust or mass cannot be read.</summary>
internal readonly record struct CargoReading(double Cargo, double StorageMax, CargoDrive? Drive);

internal interface ICargoSensors
{
    CargoReading Read();
}

/// <summary>
/// The cargo of one ship and how much it may carry: the smaller of the safe thrust limit
/// (<see cref="LoadLimits.MaxCargo"/>) and the storage space. Pure; the game is behind <see cref="ICargoSensors"/>.
/// </summary>
internal sealed class ShipCargo
{
    private readonly ICargoSensors sensors;

    public ShipCargo(ICargoSensors sensors) => this.sensors = sensors;

    /// <summary>
    /// The weight of the ship without cargo, kept while it drills. The game's ship mass follows the inventories in
    /// steps, so during drilling "mass minus cargo" is too small by what has not reached the mass yet.
    /// </summary>
    public double? HeldEmptyWeight { get; private set; }

    public CargoLoad Load()
    {
        CargoReading reading = sensors.Read();
        // No thrust in some direction is not the same as "may carry nothing".
        if (reading.Drive is not { } drive || !(drive.MinSpeed > 0) || drive.Thrust.FirstMissingDirection != null)
            return new CargoLoad(reading.Cargo, null);
        double mass = HeldEmptyWeight is { } empty ? empty + reading.Cargo : drive.Mass;
        double maxMass = LoadLimits.MaxMassAnyAngle(drive.Thrust, drive.MinSpeed);
        return new CargoLoad(reading.Cargo, Math.Min(LoadLimits.MaxCargo(maxMass, mass, reading.Cargo), reading.StorageMax));
    }

    /// <summary>
    /// Takes the empty weight now, with the cargo steady (before drilling). One that is held stays. False when nothing
    /// new was taken.
    /// </summary>
    public bool HoldEmptyWeight()
    {
        if (HeldEmptyWeight != null) return false;
        CargoReading reading = sensors.Read();
        if (reading.Drive is not { } drive || !(drive.Mass > reading.Cargo)) return false;
        HeldEmptyWeight = drive.Mass - reading.Cargo;
        return true;
    }

    public void ReleaseEmptyWeight() => HeldEmptyWeight = null;
}
