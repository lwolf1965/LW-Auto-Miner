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

    public static bool InSpace(double gravity) => gravity < SpaceBelowG * StandardGravity;

    /// <summary>In space: the cargo limit that this thrust alone would give, without the storage space.</summary>
    public static double MaxCargo(double thrust, double shipMass, double minSpeed) =>
        LoadLimits.MaxCargo(LoadLimits.MaxMass(thrust, LoadLimits.WorstAnglePart, minSpeed), shipMass, 0);

    /// <summary>In gravity: the total mass this thrust can just hold, with no margin.</summary>
    public static double MassHeld(double thrust, double gravity) => thrust / gravity;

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
