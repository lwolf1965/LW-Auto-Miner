using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class ShipCargoTests
{
    private sealed class FakeSensors : ICargoSensors
    {
        public double Cargo = 500;
        public double Mass = 14771;
        public double StorageMax = 6_417_700;
        public bool NoDrive;
        public double Down = 600_000;

        public CargoReading Read() => new(Cargo, StorageMax, NoDrive ? null
            : new CargoDrive(new ShipThrust(600_000, 600_000, 600_000, 600_000, 600_000, Down), Mass, 0.05));
    }

    public static void TheHeldEmptyWeightKeepsTheMaximumStillWhileTheShipMassLags()
    {
        FakeSensors sensors = new();
        ShipCargo cargo = new(sensors);
        double before = cargo.Load().MaxMass!.Value;
        Assert.True(cargo.HoldEmptyWeight(), "taken");
        sensors.Cargo += 4500; // the inventories have it, the ship mass not yet
        Assert.Near(before, cargo.Load().MaxMass!.Value, "held");
        sensors.Mass += 4500;
        Assert.Near(before, cargo.Load().MaxMass!.Value, "after the mass step");
    }

    public static void WithoutAHeldWeightTheMaximumMovesAsBefore()
    {
        FakeSensors sensors = new();
        ShipCargo cargo = new(sensors);
        double before = cargo.Load().MaxMass!.Value;
        sensors.Cargo += 4500;
        Assert.Near(before + 4500, cargo.Load().MaxMass!.Value, "the old fault");
    }

    public static void AHeldWeightStaysUntilItIsReleased()
    {
        FakeSensors sensors = new();
        ShipCargo cargo = new(sensors);
        cargo.HoldEmptyWeight();
        sensors.Cargo += 4500;
        Assert.False(cargo.HoldEmptyWeight(), "the first one stays");
        Assert.Near(14271, cargo.HeldEmptyWeight!.Value, "first");
        cargo.ReleaseEmptyWeight();
        Assert.True(cargo.HeldEmptyWeight == null, "released");
    }

    public static void TheMaximumIsTheSmallerOfThrustAndStorageAndUnknownWithoutThrust()
    {
        FakeSensors sensors = new() { StorageMax = 1000 };
        ShipCargo cargo = new(sensors);
        Assert.Near(1000, cargo.Load().MaxMass!.Value, "storage");
        sensors.Down = 0;
        Assert.True(cargo.Load().MaxMass == null, "a direction without thrust");
        sensors.NoDrive = true;
        Assert.True(cargo.Load().MaxMass == null, "no drive");
        Assert.False(cargo.HoldEmptyWeight(), "nothing to take");
    }
}
