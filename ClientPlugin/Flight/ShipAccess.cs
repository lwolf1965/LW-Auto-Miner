using Keen.Game2.Simulation.GameSystems.RangedAffectGenerators.Atmosphere;
using Keen.VRage.DCS.Accessors;
using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Gravity;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;

namespace ClientPlugin.Flight;

/// <summary>A miner's cockpit; its front and up are grid axes.</summary>
internal readonly record struct Cockpit(string Name, Vector3 Front, Vector3 Up);

internal static class ShipAccess
{
    /// <summary>
    /// The grid's own pose, at the grid origin: for what is given in grid places, as the ship box and the blocks. The
    /// origin may be far from the ship.
    /// </summary>
    public static WorldTransform GridTransform(CubeGridComponent grid) => Transform(grid.Entity);

    /// <summary>
    /// Where the flying ship is: the grid's rotation at the ship's point (<see cref="ShipPoint"/>). Lines, turns and
    /// distances flown are measured here. Only for a miner in a flight.
    /// </summary>
    public static WorldTransform ShipTransform(CubeGridComponent grid)
    {
        WorldTransform pose = GridTransform(grid);
        return new WorldTransform(pose.ToWorld(Ship.PointOf(grid)), pose.Orientation);
    }


    public static WorldTransform Transform(Entity entity) => EntityTransformFunctions.GetWorldTransform(entity.Data);

    public static Vector3 Velocity(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        return data.Has<RigidBodyData>() ? data.Get<RigidBodyData>().LinearVelocity : Vector3.Zero;
    }

    /// <summary>The game's per-world-axis speed cut-off for thrust, for the log. Null if the grid has no movement data.</summary>
    public static float? MinSpeed(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        return data.Has<MovementData>() ? data.Get<MovementData>().Definition.Value.MinSpeed : null;
    }

    public static bool HasPilot(GridInfo info) =>
        info.Blocks.Any(b => b.Entity.TryGet<SeatComponent>()?.HasPilot == true);

    /// <summary>
    /// How the miner's cockpit sits in the grid, as the game turns the pilot's input: the first block with a cockpit
    /// part, else the first seat. Null without a seat.
    /// </summary>
    public static Cockpit? Cockpit(GridInfo info)
    {
        BlockInfo block = info.Blocks.FirstOrDefault(b => b.Entity.TryGet<CockpitComponent>() != null) ??
                          info.Blocks.FirstOrDefault(b => b.Entity.TryGet<SeatComponent>() != null);
        if (block == null) return null;
        Quaternion inGrid = Quaternion.Inverse(GridTransform(info.Grid).Orientation) * Transform(block.Entity).Orientation;
        Vector3 front = ShipAxes.NearestAxis(Vector3.Transform(new Vector3(0, 0, -1), inGrid)).Axis;
        Vector3 up = ShipAxes.NearestAxis(Vector3.Transform(new Vector3(0, 1, 0), inGrid)).Axis;
        return new Cockpit(block.Name, front, up);
    }

    public static bool HasWorkingGyro(GridInfo info) =>
        info.Blocks.Any(b => b.Block.Working && b.Entity.TryGet<GyroscopeComponent>() != null);

    /// <summary>
    /// The point the ship turns around, in grid axes. <see cref="Velocity"/> is its speed. False if there are no mass
    /// data.
    /// </summary>
    public static bool TryCentreOfMass(CubeGridComponent grid, out Vector3 inGrid)
    {
        DEntityContext data = grid.Entity.Data;
        inGrid = data.Has<RigidBodyMassProperties>() ? data.Get<RigidBodyMassProperties>().CenterOfMass : Vector3.Zero;
        return data.Has<RigidBodyMassProperties>();
    }

    /// <summary>
    /// The movement input for an acceleration in ship axes, see <see cref="ThrustMath.TryDrive"/>.
    /// </summary>
    public static bool TryDriveInput(CubeGridComponent grid, Vector3 acceleration, Vector3 moving, out Vector3 movement)
    {
        movement = Vector3.Zero;
        if (!TrySteering(grid, out Steering steering) ||
            !ThrustMath.TryDrive(steering.Thrust.Positive, steering.Thrust.Negative,
                acceleration * (float)steering.Mass, moving, out Vector3 even, steering.Mass))
            return false;
        movement = GravitySteering.GameInput(even, steering.Raw, steering.Hold);
        return true;
    }

    /// <summary>
    /// The game input for an input made with steering thrust (<see cref="TryInputVector"/>), see
    /// <see cref="GravitySteering"/>. False while the thrust cannot be read.
    /// </summary>
    public static bool TryGameInput(CubeGridComponent grid, Vector3 even, out Vector3 movement)
    {
        movement = Vector3.Zero;
        if (!TrySteering(grid, out Steering steering)) return false;
        movement = GravitySteering.GameInput(even, steering.Raw, steering.Hold);
        return true;
    }

    /// <summary>
    /// Gravity in world axes, m/s²; zero in no gravity. The game keeps it on each grid; what the thrusters hold of it
    /// is not taken off.
    /// </summary>
    public static Vector3 Gravity(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        if (!data.Has<GravityEffectData>()) return Vector3.Zero;
        Vector3 sum = data.Get<GravityEffectData>().GravitySum;
        return float.IsFinite(sum.LengthSquared()) ? sum : Vector3.Zero;
    }

    public static Vector3 GravityInShipAxes(CubeGridComponent grid) =>
        Vector3.Transform(Gravity(grid), Quaternion.Inverse(GridTransform(grid).Orientation));

    /// <summary>The air at the ship; 0 in space and on a moon without air.</summary>
    public static float AirDensity(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        return data.Has<AirData>() ? data.Get<AirData>().Density : 0;
    }

    /// <summary>See <see cref="ThrustRules.MayMiss"/>.</summary>
    public static ShipDirection? MayMiss(CubeGridComponent grid) =>
        ThrustRules.MayMiss(GravityInShipAxes(grid), AirDensity(grid));

    public static bool SteeringModeActive(CubeGridComponent grid) => grid.Entity.Data.Has<TargetControlData>();

    public static bool HasControlData(CubeGridComponent grid) => grid.Entity.Data.Has<ControlData>();

    public static Vector3 ReadMovement(CubeGridComponent grid) => grid.Entity.Data.Get<ControlData>().Movement;

    /// <summary>
    /// Writes thrust input and sets the turn rate to zero. Only this method and <see cref="WriteMoveAndTurn"/> write
    /// ship input. The game keeps the value until it is written again.
    /// </summary>
    public static void WriteMovement(CubeGridComponent grid, Vector3 movement)
    {
        DEntityContext data = grid.Entity.Data;
        data.Set<ControlData>(new ControlData { Movement = movement, Rotation = Vector3.Zero });
        if (data.Has<AngularControlData>())
            data.Set<AngularControlData>(new AngularControlData { TargetAngularVelocity = Vector3.Zero });
    }

    /// <summary>
    /// Thrust input and turn rate (rad/s), both in grid axes. False when the grid has no gyroscope control data.
    /// </summary>
    public static bool WriteMoveAndTurn(CubeGridComponent grid, Vector3 movement, Vector3 localAngularVelocity)
    {
        DEntityContext data = grid.Entity.Data;
        if (!data.Has<AngularControlData>()) return false;
        data.Set<ControlData>(new ControlData { Movement = movement, Rotation = Vector3.Zero });
        data.Set<AngularControlData>(new AngularControlData { TargetAngularVelocity = localAngularVelocity });
        return true;
    }

    /// <summary>Turn speed in world axes, rad/s.</summary>
    public static Vector3 AngularVelocity(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        return data.Has<RigidBodyData>() ? data.Get<RigidBodyData>().AngularVelocity : Vector3.Zero;
    }

    /// <summary>The grid origin if there is no box.</summary>
    public static Vector3D BoxCentre(CubeGridComponent grid) => GridTransform(grid).ToWorld(BoxCentreInGrid(grid));

    /// <summary>The middle of the ship box in grid axes; the grid origin if there is no box.</summary>
    public static Vector3 BoxCentreInGrid(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        return data.Has<BoundingBoxData>() ? data.Get<BoundingBoxData>().BoundingBox.Center : Vector3.Zero;
    }

    /// <summary>The size of the ship box, in grid axes. False if there is no box.</summary>
    public static bool TryBoxSize(CubeGridComponent grid, out Vector3 size)
    {
        DEntityContext data = grid.Entity.Data;
        size = data.Has<BoundingBoxData>() ? data.Get<BoundingBoxData>().BoundingBox.Size : Vector3.Zero;
        return data.Has<BoundingBoxData>();
    }

    public static bool DampenersOn(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        return data.GetDampenerState() == DampenerState.Absolute;
    }

    /// <summary>Absolute dampeners, also in place of "relative to target". Left on afterwards.</summary>
    public static void EnsureDampenersOn(CubeGridComponent grid)
    {
        DEntityContext data = grid.Entity.Data;
        DampenerState state = data.GetDampenerState();
        if (state == DampenerState.Absolute) return;
        if (state == DampenerState.Off) data.ToggleDampeners();
        else
        {
            data.TryRemove<RelativeDampeningData>();
            if (!data.Has<DampeningData>()) data.Set<DampeningData>(default(DampeningData));
        }
    }

    /// <summary>
    /// Steering thrust (<see cref="GravitySteering"/>) in newtons along +axis and along -axis, in grid axes; for a
    /// slanted axis see <see cref="ThrustMath"/>. In no gravity it is the thrusters' own.
    /// </summary>
    public static bool TryThrust(CubeGridComponent grid, Vector3 axis, out double forward, out double back, out double mass)
    {
        forward = back = mass = 0;
        if (!TrySteering(grid, out Steering steering)) return false;
        mass = steering.Mass;
        forward = ThrustMath.Along(steering.Thrust.Positive, steering.Thrust.Negative, axis);
        back = ThrustMath.Along(steering.Thrust.Positive, steering.Thrust.Negative, -axis);
        return forward > 0 && back > 0 && mass > 0;
    }

    /// <summary>What the thrusters give, whatever gravity does.</summary>
    public static bool TryAllThrust(CubeGridComponent grid, out ShipThrust thrust, out double mass)
    {
        thrust = default;
        if (!TryThrustData(grid, out Thrust6Directions max, out mass)) return false;
        thrust = PerGridAxis(max.Positive, max.Negative);
        return mass > 0;
    }

    /// <summary>The steering thrust in all six grid directions, see <see cref="GravitySteering"/>.</summary>
    public static bool TryAllSteeringThrust(CubeGridComponent grid, out ShipThrust thrust, out double mass)
    {
        thrust = default;
        mass = 0;
        if (!TrySteering(grid, out Steering steering)) return false;
        mass = steering.Mass;
        thrust = PerGridAxis(steering.Thrust.Positive, steering.Thrust.Negative);
        return mass > 0;
    }

    private static ShipThrust PerGridAxis(Vector3 positive, Vector3 negative)
    {
        double In(Vector3 axis) => ThrustMath.Along(positive, negative, axis);
        return new ShipThrust(
            Forward: In(new Vector3(0, 0, -1)), Backward: In(new Vector3(0, 0, 1)),
            Left: In(new Vector3(-1, 0, 0)), Right: In(new Vector3(1, 0, 0)),
            Up: In(new Vector3(0, 1, 0)), Down: In(new Vector3(0, -1, 0)));
    }

    /// <summary>The thrusters' own thrust, the force that holds the ship against gravity, and what steering gets.</summary>
    private readonly record struct Steering(
        GravitySteering.Thrust Raw, Vector3 Hold, GravitySteering.Thrust Thrust, double Mass);

    /// <summary>At this moment: both follow the ship's attitude and mass.</summary>
    private static bool TrySteering(CubeGridComponent grid, out Steering steering)
    {
        steering = default;
        if (!TryThrustData(grid, out Thrust6Directions max, out double mass)) return false;
        GravitySteering.Thrust raw = new(max.Positive, max.Negative);
        Vector3 gravity = GravityInShipAxes(grid);
        Vector3 hold = ThrustRules.InSpace(gravity.Length()) ? Vector3.Zero : -gravity * (float)mass;
        steering = new Steering(raw, hold, GravitySteering.Steering(raw, hold), mass);
        return true;
    }

    /// <summary>The largest thrust per grid direction, and the mass; false while the game has not set both.</summary>
    private static bool TryThrustData(CubeGridComponent grid, out Thrust6Directions thrust, out double mass)
    {
        thrust = default;
        mass = 0;
        DEntityContext data = grid.Entity.Data;
        if (!data.Has<MaxThrustData>() || !data.Has<RigidBodyMassProperties>()) return false;
        thrust = data.Get<MaxThrustData>().Regular;
        mass = data.Get<RigidBodyMassProperties>().Mass;
        return true;
    }

    /// <summary>The cargo of the ship and its maximum, see <see cref="ShipCargo"/>.</summary>
    public static CargoLoad ReadCargoLoad(GridInfo info) => Ship.Of(info).Cargo.Load();

    /// <summary>
    /// The input for a share of the steering thrust along a grid axis or a slanted one. Inputs may be added;
    /// <see cref="TryGameInput"/> turns the sum into what the game gets.
    /// </summary>
    public static bool TryInputVector(CubeGridComponent grid, Vector3 axis, float share, out Vector3 movement)
    {
        movement = Vector3.Zero;
        if (!TrySteering(grid, out Steering steering)) return false;
        movement = ThrustMath.Input(steering.Thrust.Positive, steering.Thrust.Negative, axis, share);
        return true;
    }

    public static HashSet<CubeGridComponent> ShipGrids(CubeGridComponent grid)
    {
        HashSet<CubeGridComponent> grids = new() { grid };
        foreach (Entity entity in grid.GetAllGridsInShip())
        {
            CubeGridComponent other = entity.TryGet<CubeGridComponent>();
            if (other != null) grids.Add(other);
        }
        return grids;
    }

    /// <summary>Opposite to where the connector points.</summary>
    public static bool TryDepartureAxis(CubeGridComponent grid, ConnectorComponent connector, out Vector3 axis, out string name)
    {
        Quaternion orientation = GridTransform(grid).Orientation;
        Vector3 outwards = -connector.WorldSpacePivotTransform.Orientation.GetForward();
        (Vector3 Axis, string Name) best = ShipAxes.All
            .OrderByDescending(a => Vector3.Dot(Vector3.Transform(a.Axis, orientation), outwards)).First();
        axis = best.Axis;
        name = best.Name;
        return Vector3.Dot(Vector3.Transform(best.Axis, orientation), outwards) >= 0.99f;
    }

    public static double AngleDegrees(Quaternion a, Quaternion b)
    {
        float forward = Vector3.Dot(Vector3.Transform(new Vector3(0, 0, -1), a), Vector3.Transform(new Vector3(0, 0, -1), b));
        float up = Vector3.Dot(Vector3.Transform(new Vector3(0, 1, 0), a), Vector3.Transform(new Vector3(0, 1, 0), b));
        return Math.Acos(Math.Clamp(Math.Min(forward, up), -1f, 1f)) * 180 / Math.PI;
    }
}
