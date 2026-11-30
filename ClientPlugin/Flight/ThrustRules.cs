using System.Linq;
using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>The tonnage a thrust direction can manage, and thrust seen along the drills. Pure maths.</summary>
internal static class ThrustRules
{
    /// <summary>Standard gravity, m/s², the game's 1 g.</summary>
    public const double StandardGravity = 9.80665;

    /// <summary>Weaker gravity than this counts as space.</summary>
    private const double SpaceBelowG = 0.01;

    /// <summary>In gravity: the part of the lift that a full ship keeps spare.</summary>
    public const double SpareLiftShare = 0.2;

    public static bool InSpace(double gravity) => gravity < SpaceBelowG * StandardGravity;

    /// <summary>In space: the cargo limit that this thrust alone would give, without the storage space.</summary>
    public static double MaxCargo(double thrust, double shipMass, double minSpeed) =>
        LoadLimits.MaxCargo(LoadLimits.MaxMass(thrust, LoadLimits.WorstAnglePart, minSpeed), shipMass, 0);

    /// <summary>In gravity: the total mass this thrust can just hold, with no margin.</summary>
    public static double MassHeld(double thrust, double gravity) => thrust / gravity;

    /// <summary>In gravity: the cargo that leaves <see cref="SpareLiftShare"/> of the lift spare, never below 0.</summary>
    public static double MaxCargoWithSpare(double lift, double gravity, double shipWeight) =>
        Math.Max(0, MassHeld((1 - SpareLiftShare) * lift, gravity) - shipWeight);

    /// <summary>
    /// The thrust that holds the ship up: that of the grid direction nearest to "up". <paramref name="gravity"/> points
    /// down, in grid axes.
    /// </summary>
    public static double Lift(in ShipThrust grid, Vector3 gravity) => Along(grid, ShipAxes.NearestAxis(-gravity).Axis);

    /// <summary>
    /// The one grid direction a ship may be without: the one pointing down, and only in gravity with air around it.
    /// The game takes it down by holding it less (<see cref="GravitySteering"/>). Null where all six are needed.
    /// </summary>
    public static ShipDirection? MayMiss(Vector3 gravity, double airDensity) =>
        InSpace(gravity.Length()) || !(airDensity > 0) ? null : DirectionOf(ShipAxes.NearestAxis(gravity).Axis);

    /// <summary>The name of a grid axis as a direction.</summary>
    public static ShipDirection DirectionOf(Vector3 axis) =>
        axis.Z < -0.5f ? ShipDirection.Forward : axis.Z > 0.5f ? ShipDirection.Back :
        axis.X < -0.5f ? ShipDirection.Left : axis.X > 0.5f ? ShipDirection.Right :
        axis.Y > 0.5f ? ShipDirection.Up : ShipDirection.Down;

    /// <summary>What a grid direction is as seen along drills that look along <paramref name="nose"/>.</summary>
    public static ShipDirection SeenAlongDrills(ShipDirection grid, Vector3 nose) =>
        Enum.GetValues<ShipDirection>().First(seen => DirectionOf(DrillAxis(seen, nose)) == grid);

    private static Vector3 DrillAxis(ShipDirection seen, Vector3 nose) => seen switch
    {
        ShipDirection.Forward => nose,
        ShipDirection.Back => -nose,
        ShipDirection.Left => ParallelLine.Axis(LineSide.Left, nose),
        ShipDirection.Right => ParallelLine.Axis(LineSide.Right, nose),
        ShipDirection.Up => ParallelLine.Axis(LineSide.Up, nose),
        _ => ParallelLine.Axis(LineSide.Down, nose)
    };

    /// <summary>Grid thrust as seen along drills that look along <paramref name="nose"/>, a grid axis.</summary>
    public static ShipThrust AlongDrills(in ShipThrust grid, Vector3 nose) =>
        new(Forward: Along(grid, nose), Backward: Along(grid, -nose),
            Left: Along(grid, ParallelLine.Axis(LineSide.Left, nose)),
            Right: Along(grid, ParallelLine.Axis(LineSide.Right, nose)),
            Up: Along(grid, ParallelLine.Axis(LineSide.Up, nose)),
            Down: Along(grid, ParallelLine.Axis(LineSide.Down, nose)));

    private static double Along(in ShipThrust grid, Vector3 axis) =>
        axis.Z < -0.5f ? grid.Forward : axis.Z > 0.5f ? grid.Backward :
        axis.X < -0.5f ? grid.Left : axis.X > 0.5f ? grid.Right :
        axis.Y > 0.5f ? grid.Up : grid.Down;

    public static double In(in ShipThrust thrust, ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => thrust.Forward,
        ShipDirection.Back => thrust.Backward,
        ShipDirection.Left => thrust.Left,
        ShipDirection.Right => thrust.Right,
        ShipDirection.Up => thrust.Up,
        ShipDirection.Down => thrust.Down,
        _ => throw new ArgumentOutOfRangeException(nameof(direction))
    };
}
