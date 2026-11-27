using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;

namespace ClientPlugin.Flight;

internal static class ShipAccess
{
    public static WorldTransform Transform(CubeGridComponent grid) => Transform(grid.Entity);

    public static WorldTransform Transform(Entity entity) => EntityTransformFunctions.GetWorldTransform(entity.Data);

    public static Vector3 Velocity(CubeGridComponent grid)
    {
        var data = grid.Entity.Data;
        return data.Has<RigidBodyData>() ? data.Get<RigidBodyData>().LinearVelocity : Vector3.Zero;
    }

    /// <summary>The game's per-world-axis speed cut-off for thrust, for the log. Null if the grid has no movement data.</summary>
    public static float? MinSpeed(CubeGridComponent grid)
    {
        var data = grid.Entity.Data;
        return data.Has<MovementData>() ? data.Get<MovementData>().Definition.Value.MinSpeed : null;
    }

    public static bool HasPilot(GridInfo info) =>
        info.Blocks.Any(b => b.Entity.TryGet<SeatComponent>()?.HasPilot == true);

    public static bool HasWorkingGyro(GridInfo info) =>
        info.Blocks.Any(b => b.Block.Working && b.Entity.TryGet<GyroscopeComponent>() != null);

    public static bool SteeringModeActive(CubeGridComponent grid) => grid.Entity.Data.Has<TargetControlData>();

    public static bool HasControlData(CubeGridComponent grid) => grid.Entity.Data.Has<ControlData>();

    public static Vector3 ReadMovement(CubeGridComponent grid) => grid.Entity.Data.Get<ControlData>().Movement;

    /// <summary>
    /// Writes thrust input and sets the turn rate to zero. Only this method and <see cref="WriteMoveAndTurn"/> write
    /// ship input. The game keeps the value until it is written again.
    /// </summary>
    public static void WriteMovement(CubeGridComponent grid, Vector3 movement)
    {
        var data = grid.Entity.Data;
        data.Set<ControlData>(new ControlData { Movement = movement, Rotation = Vector3.Zero });
        if (data.Has<AngularControlData>())
            data.Set<AngularControlData>(new AngularControlData { TargetAngularVelocity = Vector3.Zero });
    }

    /// <summary>
    /// Thrust input and turn rate (rad/s), both in grid axes. False when the grid has no gyroscope control data.
    /// </summary>
    public static bool WriteMoveAndTurn(CubeGridComponent grid, Vector3 movement, Vector3 localAngularVelocity)
    {
        var data = grid.Entity.Data;
        if (!data.Has<AngularControlData>()) return false;
        data.Set<ControlData>(new ControlData { Movement = movement, Rotation = Vector3.Zero });
        data.Set<AngularControlData>(new AngularControlData { TargetAngularVelocity = localAngularVelocity });
        return true;
    }

    /// <summary>Turn speed in world axes, rad/s.</summary>
    public static Vector3 AngularVelocity(CubeGridComponent grid)
    {
        var data = grid.Entity.Data;
        return data.Has<RigidBodyData>() ? data.Get<RigidBodyData>().AngularVelocity : Vector3.Zero;
    }

    /// <summary>The grid origin if there is no box.</summary>
    public static Vector3D BoxCentre(CubeGridComponent grid)
    {
        var pose = Transform(grid);
        var data = grid.Entity.Data;
        if (!data.Has<BoundingBoxData>()) return pose.Position;
        return pose.Position + (Vector3D)Vector3.Transform(data.Get<BoundingBoxData>().BoundingBox.Center, pose.Orientation);
    }

    public static bool DampenersOn(CubeGridComponent grid)
    {
        var data = grid.Entity.Data;
        return data.GetDampenerState() == DampenerState.Absolute;
    }

    /// <summary>Absolute dampeners, also in place of "relative to target". Left on afterwards.</summary>
    public static void EnsureDampenersOn(CubeGridComponent grid)
    {
        var data = grid.Entity.Data;
        var state = data.GetDampenerState();
        if (state == DampenerState.Absolute) return;
        if (state == DampenerState.Off) data.ToggleDampeners();
        else
        {
            data.TryRemove<RelativeDampeningData>();
            if (!data.Has<DampeningData>()) data.Set<DampeningData>(default(DampeningData));
        }
    }

    /// <summary>Thrust in newtons for input along +axis and along -axis of the grid.</summary>
    public static bool TryThrust(CubeGridComponent grid, Vector3 axis, out double forward, out double back, out double mass)
    {
        forward = back = mass = 0;
        var data = grid.Entity.Data;
        if (!data.Has<MaxThrustData>() || !data.Has<RigidBodyMassProperties>()) return false;
        var thrust = data.Get<MaxThrustData>().Regular;
        forward = Along(thrust.Positive, thrust.Negative, axis);
        back = Along(thrust.Positive, thrust.Negative, -axis);
        mass = data.Get<RigidBodyMassProperties>().Mass;
        return forward > 0 && back > 0 && mass > 0;
    }

    public static bool TryAllThrust(CubeGridComponent grid, out ShipThrust thrust, out double mass)
    {
        thrust = default;
        mass = 0;
        var data = grid.Entity.Data;
        if (!data.Has<MaxThrustData>() || !data.Has<RigidBodyMassProperties>()) return false;
        var max = data.Get<MaxThrustData>().Regular;
        double In(Vector3 axis) => Along(max.Positive, max.Negative, axis);
        thrust = new ShipThrust(
            Forward: In(new Vector3(0, 0, -1)), Backward: In(new Vector3(0, 0, 1)),
            Left: In(new Vector3(-1, 0, 0)), Right: In(new Vector3(1, 0, 0)),
            Up: In(new Vector3(0, 1, 0)), Down: In(new Vector3(0, -1, 0)));
        mass = data.Get<RigidBodyMassProperties>().Mass;
        return mass > 0;
    }

    /// <summary>
    /// The maximum is the smaller of the safe thrust limit (<see cref="LoadLimits.MaxCargo"/>) and the storage space.
    /// </summary>
    public static CargoLoad ReadCargoLoad(GridInfo info)
    {
        var space = CargoStorage.Read(info);
        var cargo = space.TotalMass;
        var minSpeed = MinSpeed(info.Grid);
        if (minSpeed is not > 0 || !TryAllThrust(info.Grid, out var thrust, out var mass)) return new CargoLoad(cargo, null);
        // No thrust in some direction is not the same as "may carry nothing".
        if (thrust.FirstMissingDirection != null) return new CargoLoad(cargo, null);
        var maxMass = LoadLimits.MaxMassAnyAngle(thrust, minSpeed.Value);
        var thrustMax = LoadLimits.MaxCargo(maxMass, mass, cargo);
        return new CargoLoad(cargo, Math.Min(thrustMax, space.MaxTotalMass));
    }

    private static double Along(Vector3 positive, Vector3 negative, Vector3 axis)
    {
        if (axis.X != 0) return axis.X > 0 ? positive.X : negative.X;
        if (axis.Y != 0) return axis.Y > 0 ? positive.Y : negative.Y;
        return axis.Z > 0 ? positive.Z : negative.Z;
    }

    public static HashSet<CubeGridComponent> ShipGrids(CubeGridComponent grid)
    {
        var grids = new HashSet<CubeGridComponent> { grid };
        foreach (var entity in grid.GetAllGridsInShip())
        {
            var other = entity.TryGet<CubeGridComponent>();
            if (other != null) grids.Add(other);
        }
        return grids;
    }

    /// <summary>Opposite to where the connector points.</summary>
    public static bool TryDepartureAxis(CubeGridComponent grid, ConnectorComponent connector, out Vector3 axis, out string name)
    {
        var orientation = Transform(grid).Orientation;
        var outwards = -connector.WorldSpacePivotTransform.Orientation.GetForward();
        var best = ShipAxes.All.OrderByDescending(a => Vector3.Dot(Vector3.Transform(a.Axis, orientation), outwards)).First();
        axis = best.Axis;
        name = best.Name;
        return Vector3.Dot(Vector3.Transform(best.Axis, orientation), outwards) >= 0.99f;
    }

    public static double AngleDegrees(Quaternion a, Quaternion b)
    {
        var forward = Vector3.Dot(Vector3.Transform(new Vector3(0, 0, -1), a), Vector3.Transform(new Vector3(0, 0, -1), b));
        var up = Vector3.Dot(Vector3.Transform(new Vector3(0, 1, 0), a), Vector3.Transform(new Vector3(0, 1, 0), b));
        return Math.Acos(Math.Clamp(Math.Min(forward, up), -1f, 1f)) * 180 / Math.PI;
    }
}
