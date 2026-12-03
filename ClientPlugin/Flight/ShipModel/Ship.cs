using Keen.VRage.Library.Mathematics;
using System;
using System.Runtime.CompilerServices;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;

namespace ClientPlugin.Flight;

/// <summary>
/// One miner ship: ask it for its cargo, power, drills, antennas, ore detectors and thrusters. It lives as long as its grid, longer than a flight. Server
/// update thread only. Thrust, steering and the pose are still read through <see cref="ShipAccess"/>; the ship keeps
/// the point of the grid that the pose is read at.
/// </summary>
internal sealed class Ship : ICargoSensors
{
    private static readonly ConditionalWeakTable<CubeGridComponent, Ship> Known = new();

    private Ship(GridInfo info)
    {
        Info = info;
        Cargo = new ShipCargo(this);
        Power = new ShipPower(this);
        Drills = new ShipDrills(this);
        Equipment = new ShipEquipment(this);
        Thrusters = new ShipThrusters(this);
    }

    /// <summary>The grid and its blocks as the newest scan has them.</summary>
    public GridInfo Info { get; private set; }

    public ShipCargo Cargo { get; }
    public ShipPower Power { get; }
    public ShipDrills Drills { get; }
    public ShipEquipment Equipment { get; }
    public ShipThrusters Thrusters { get; }

    private Vector3? point;

    /// <summary>The ship's point (<see cref="ShipPoint"/>) for the flight that begins, in grid axes.</summary>
    public static void HoldPoint(GridInfo info, Vector3 pointInGrid) => Of(info).point = pointInGrid;

    /// <summary>Throws without a held point: a pose at the wrong place must not fly the ship.</summary>
    public static Vector3 PointOf(CubeGridComponent grid) =>
        Known.TryGetValue(grid, out Ship ship) && ship.point is { } held
            ? held
            : throw new InvalidOperationException("no ship point is held for this miner");

    public static Ship Of(GridInfo info)
    {
        Ship ship = Known.GetValue(info.Grid, _ => new Ship(info));
        ship.Info = info;
        return ship;
    }

    CargoReading ICargoSensors.Read()
    {
        CargoSpace space = CargoStorage.Read(Info);
        float? minSpeed = ShipAccess.MinSpeed(Info.Grid);
        CargoDrive? drive = minSpeed is { } speed &&
            ShipAccess.TryAllThrust(Info.Grid, out ShipThrust thrust, out double mass)
            ? DriveOf(thrust, mass, speed)
            : null;
        return new CargoReading(space.Stored, space.Capacity, drive);
    }

    private CargoDrive DriveOf(in ShipThrust thrust, double mass, double minSpeed)
    {
        Vector3 gravity = ShipAccess.GravityInShipAxes(Info.Grid);
        return new CargoDrive(thrust, mass, minSpeed, gravity.Length(), ThrustRules.Lift(thrust, gravity),
            ShipAccess.MayMiss(Info.Grid));
    }
}
