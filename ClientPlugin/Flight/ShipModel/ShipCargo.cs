using System;

namespace ClientPlugin.Flight;

/// <summary>What moves the ship: thrust, total mass and the game's thrust cut-off speed.</summary>
/// <param name="Gravity">m/s², 0 in no gravity.</param>
/// <param name="Lift">The thrust against gravity, N; not used in space.</param>
/// <param name="MayMiss">See <see cref="ThrustRules.MayMiss"/>.</param>
internal readonly record struct CargoDrive(
    ShipThrust Thrust, double Mass, double MinSpeed, double Gravity = 0, double Lift = 0,
    ShipDirection? MayMiss = null);

/// <summary>One reading, in kg. <c>Drive</c> is null when thrust or mass cannot be read.</summary>
internal readonly record struct CargoReading(double Cargo, double StorageMax, CargoDrive? Drive);

internal interface ICargoSensors
{
    CargoReading Read();
}

/// <summary>
/// The cargo of one ship and how much it may carry: the smallest of the safe thrust limit
/// (<see cref="LoadLimits.MaxCargo"/>), in gravity the spare lift limit (<see cref="ThrustRules.MaxCargoWithSpare"/>)
/// and the storage space. Pure; the game is behind <see cref="ICargoSensors"/>.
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

    /// <summary>
    /// The thrust limits as they were at the undock, with the thrusters on, kept until the trip ends (the miner docks and
    /// the next trip begins, or the flight stops; Lone 11 Dec). Docked, an automation block may switch the thrusters off
    /// and the live thrust reads none (M5, 11 Dec). Only damage could change it: a different case.
    /// </summary>
    public CargoDrive? HeldDrive { get; private set; }

    public CargoLoad Load()
    {
        CargoReading reading = sensors.Read();
        CargoDrive? held = HeldDrive is { } kept
            ? reading.Drive is { } live
                ? live with { Thrust = kept.Thrust, MinSpeed = kept.MinSpeed, MayMiss = kept.MayMiss,
                    Lift = IsComplete(live) ? live.Lift : kept.Lift }
                : kept
            : reading.Drive;
        // No thrust in some direction is not the same as "may carry nothing".
        if (held is not { } drive || !(drive.MinSpeed > 0) || drive.Thrust.FirstMissingExcept(drive.MayMiss) != null)
            return new CargoLoad(reading.Cargo, null);
        double mass = HeldEmptyWeight is { } empty ? empty + reading.Cargo : drive.Mass;
        double maxMass = LoadLimits.MaxMassAnyAngle(drive.Thrust, drive.MinSpeed, drive.MayMiss);
        double max = LoadLimits.MaxCargo(maxMass, mass, reading.Cargo);
        if (!ThrustRules.InSpace(drive.Gravity))
            max = Math.Min(max, ThrustRules.MaxCargoWithSpare(drive.Lift, drive.Gravity, mass - reading.Cargo));
        return new CargoLoad(reading.Cargo, Math.Min(max, reading.StorageMax));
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

    private static bool IsComplete(in CargoDrive drive) =>
        drive.MinSpeed > 0 && drive.Thrust.FirstMissingExcept(drive.MayMiss) == null;

    /// <summary>
    /// Takes the thrust limits now (at the undock, thrusters on). One that is held stays. False when nothing new was
    /// taken, also when the reading is not complete.
    /// </summary>
    public bool HoldDrive()
    {
        if (HeldDrive != null) return false;
        if (sensors.Read().Drive is not { } drive || !IsComplete(drive)) return false;
        HeldDrive = drive;
        return true;
    }

    /// <summary>The end of the trip: the weight and the thrust limits are read live again.</summary>
    public void ReleaseTrip()
    {
        HeldEmptyWeight = null;
        HeldDrive = null;
    }
}
