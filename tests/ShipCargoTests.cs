using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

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
        public double Gravity;
        public double Lift = 600_000;

        public CargoReading Read() => new(Cargo, StorageMax, NoDrive ? null
            : new CargoDrive(new ShipThrust(600_000, 600_000, 600_000, 600_000, 600_000, Down), Mass, 0.05,
                Gravity, Lift));
    }

    /// <summary>The atmospheric M10 of 30 Nov: 560 kN of lift, 12.566 t without cargo.</summary>
    public static void InGravityAFullShipKeepsAFifthOfItsLiftSpare()
    {
        FakeSensors sensors = new() { Gravity = ThrustRules.StandardGravity, Lift = 560_000, Mass = 12_566, Cargo = 0 };
        ShipCargo cargo = new(sensors);
        double full = 0.8 * 560_000 / ThrustRules.StandardGravity;
        Assert.Near(full - 12_566, cargo.Load().MaxMass!.Value, "empty");
        sensors.Mass += 20_000;
        sensors.Cargo = 20_000;
        Assert.Near(full - 12_566, cargo.Load().MaxMass!.Value, "with cargo");
        sensors.Lift = 100_000;
        Assert.Near(0, cargo.Load().MaxMass!.Value, "cannot lift itself with the spare");
    }

    public static void WithoutDownThrustThereIsALimitWhereTheShipMayMissIt()
    {
        CargoDrive drive = new(new ShipThrust(120_000, 120_000, 120_000, 120_000, 560_000, 0), 12_566, 0.005,
            ThrustRules.StandardGravity, 560_000, ShipDirection.Down);
        double? max = new ShipCargo(new One(drive)).Load().MaxMass;
        Assert.Near(0.8 * 560_000 / ThrustRules.StandardGravity - 12_566, max!.Value, "spare lift");
        Assert.True(new ShipCargo(new One(drive with { MayMiss = null })).Load().MaxMass == null, "elsewhere");
    }

    private sealed class One(CargoDrive drive) : ICargoSensors
    {
        public CargoReading Read() => new(0, 6_000_000, drive);
    }

    public static void InSpaceTheLiftDoesNotCount()
    {
        FakeSensors sensors = new() { Lift = 600_000 };
        double without = new ShipCargo(sensors).Load().MaxMass!.Value;
        sensors.Lift = 1;
        sensors.Gravity = 0.005 * ThrustRules.StandardGravity;
        Assert.Near(without, new ShipCargo(sensors).Load().MaxMass!.Value, "space");
    }

    public static void LiftIsTheThrustOfTheGridDirectionNearestToUp()
    {
        ShipThrust thrust = new(Forward: 1, Backward: 2, Left: 3, Right: 4, Up: 5, Down: 6);
        Assert.Near(5, ThrustRules.Lift(thrust, new Vector3(0.1f, -9.7f, -3.2f)), "level, nose down");
        Assert.Near(2, ThrustRules.Lift(thrust, new Vector3(0, -1, -9.7f)), "drills down");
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

    public static void TheThrustLimitsOfTheUndockCountUntilTheTripEnds()
    {
        FakeSensors sensors = new();
        ShipCargo cargo = new(sensors);
        double before = cargo.Load().MaxMass!.Value;
        Assert.True(cargo.HoldDrive(), "taken at the undock");
        sensors.Down = 0; // an automation block switched the thrusters off in the dock (M5, 11 Dec)
        Assert.Near(before, cargo.Load().MaxMass!.Value, "still the limit of the undock");
        Assert.False(cargo.HoldDrive(), "the first one stays");
        cargo.ReleaseTrip();
        Assert.True(cargo.Load().MaxMass == null, "read live again");
    }

    public static void ThrustThatIsNotThereIsNotHeld()
    {
        FakeSensors sensors = new() { Down = 0 };
        ShipCargo cargo = new(sensors);
        Assert.False(cargo.HoldDrive(), "a direction without thrust");
        sensors.Down = 600_000;
        sensors.NoDrive = true;
        Assert.False(cargo.HoldDrive(), "no drive");
        Assert.True(cargo.HeldDrive == null, "nothing held");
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
