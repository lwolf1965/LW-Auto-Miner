using ClientPlugin.Flight;
using System;
using System.Linq;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using static ClientPlugin.Probe.ProbeLog;

namespace ClientPlugin.Probe;

/// <summary>Read-only probes. Each method writes the raw values the Auto Miner design depends on.</summary>
internal static class MinerProbe
{
    public static void Grid(GridInfo info)
    {
        var grid = info.Grid;
        var motion = grid.Entity.TryGet<GridPhysicsComponent>()?.GridMotionType;
        Info($"    grid '{info.Name}': functionalBlocks={info.Blocks.Count} motion={motion?.ToString() ?? "(no physics component)"} " +
             $"static={motion == BodyArgs.Motion.Static} turnedOn={grid.GridIsTurnedOn} parkingBrake={grid.HasActiveParkingBrake}");
    }

    /// <summary>What the game calls "all grids in ship". Tells us whether it crosses connector links.</summary>
    public static void ShipGroup(GridInfo info)
    {
        var names = info.Grid.GetAllGridsInShip()
            .Select(e => e.TryGet<CubeGridComponent>()?.DisplayName.EvaluateText() ?? "(not a grid)")
            .ToList();
        Info($"    GetAllGridsInShip({info.Name}): {names.Count} -> {string.Join(", ", names)}");
    }

    public static void Port(DockLink link)
    {
        var connector = link.Block.Entity.TryGet<ConnectorComponent>();
        var pivot = connector.WorldSpacePivotTransform;
        var other = connector.GetConnectedComponent();
        var otherName = other?.Entity.TryGet<Keen.Game2.Simulation.WorldObjects.CubeBlocks.FunctionalBlockComponent>()?.DisplayName.EvaluateText();
        Info($"    connector: isConnected={connector.IsConnected} otherConnector='{otherName ?? "?"}' pivot={Vec(pivot.Position)} " +
             $"working={link.Block.Block.Working} functional={link.Block.Block.Functional}");
    }

    public static void RelativePose(GridInfo mother, GridInfo miner)
    {
        var m = EntityTransformFunctions.GetWorldTransform(mother.Grid.Entity.Data).Position;
        var p = EntityTransformFunctions.GetWorldTransform(miner.Grid.Entity.Data).Position;
        Info($"    position: world={Vec(p)} fromMotherCenter={Vector3D.Distance(m, p):0.0} m offset={Vec(p - m)}");
    }

    public static void NotDocked(GridInfo mother, GridInfo grid)
    {
        var m = EntityTransformFunctions.GetWorldTransform(mother.Grid.Entity.Data).Position;
        var p = EntityTransformFunctions.GetWorldTransform(grid.Grid.Entity.Data).Position;
        Info($"  OTHER (not directly docked) '{grid.Name}': functionalBlocks={grid.Blocks.Count} distance={Vector3D.Distance(m, p):0.0} m");
    }

    /// <summary>Data a flight controller would read: pilot input, thrust per direction, mass, dock-to-static flag.</summary>
    public static void Movement(GridInfo info)
    {
        var data = info.Grid.Entity.Data;
        Info($"    has ConnectedToStaticEntity={data.Has<ConnectedToStaticEntity>()}");

        if (data.Has<ControlData>())
        {
            var control = data.Get<ControlData>();
            Info($"    ControlData: movement={control.Movement} rotation={control.Rotation}");
        }
        else Info("    ControlData: not present on the grid");

        if (data.Has<MaxThrustData>())
        {
            var thrust = data.Get<MaxThrustData>();
            Info($"    MaxThrust regular: positive={thrust.Regular.Positive} negative={thrust.Regular.Negative}");
            Info($"    MaxThrust braking: positive={thrust.Braking.Positive} negative={thrust.Braking.Negative}");
        }
        else Info("    MaxThrustData: not present on the grid");

        if (data.Has<RigidBodyMassProperties>())
        {
            var mass = data.Get<RigidBodyMassProperties>();
            Info($"    mass={mass.Mass:0} (invMass={mass.InvMass:G4})");
        }
        else Info("    RigidBodyMassProperties: not present on the grid");

        if (data.Has<RigidBodyData>())
        {
            var body = data.Get<RigidBodyData>();
            Info($"    velocity: linear={body.LinearVelocity} angular={body.AngularVelocity}");
        }
        else Info("    RigidBodyData: not present on the grid");
    }

    public static void Equipment(GridInfo info, OreProbe ore)
    {
        int thrusters = 0, thrustersWorking = 0, gyros = 0, gyrosWorking = 0, drills = 0, detectors = 0;
        foreach (var block in info.Blocks)
        {
            var thruster = block.Entity.TryGet<ThrusterComponent>();
            if (thruster != null)
            {
                thrusters++;
                if (block.Block.Working) thrustersWorking++;
                var definition = thruster.Definition;
                Info($"    thruster '{block.Name}': working={block.Block.Working} power={definition.ThrustPower} " +
                     $"resourcesToThrust={definition.ResourcesRequiredToThrust?.ToString() ?? "none"} override={thruster.ThrustOverride}");
            }

            if (block.Entity.TryGet<GyroscopeComponent>() != null)
            {
                gyros++;
                if (block.Block.Working) gyrosWorking++;
            }

            var drill = block.Entity.TryGet<DrillComponent>();
            if (drill != null)
            {
                drills++;
                Info($"    drill '{block.Name}': working={block.Block.Working} action={drill.CurrentAction} " +
                     $"drillingVoxels={drill.IsDrillingVoxels} softActivated={drill.IsSoftActivated}");
            }

            var server = block.Entity.TryGet<OreDetectorBlockServerComponent>();
            if (server != null)
            {
                detectors++;
                OreDetector(block, server, ore);
            }
        }
        Try("drill direction", () =>
        {
            foreach (var reach in DrillNose.Read(info))
                Info($"    drill reach '{reach.Name}': origin={reach.Origin} toCut={reach.ToCut} cutForward={reach.CutForward}");
            Info($"    nose (where the drills look): " +
                 (DrillNose.TryFind(info, out _, out var nose) ? "ship-" + nose : "unclear"));
        });
        Info($"    totals: thrusters={thrustersWorking}/{thrusters} working, gyros={gyrosWorking}/{gyros} working, drills={drills}, oreDetectors={detectors}");
    }

    /// <summary>The ore detectors of one grid (used for the mother ship) and whether it can share them.</summary>
    public static void OreDetectors(GridInfo info, OreProbe ore)
    {
        var count = 0;
        foreach (var block in info.Blocks)
        {
            var server = block.Entity.TryGet<OreDetectorBlockServerComponent>();
            if (server == null) continue;
            count++;
            OreDetector(block, server, ore);
        }
        Info($"    ore detectors: {count}, grid has antenna={OreSources.HasAntenna(info)}");
    }

    private static void OreDetector(BlockInfo block, OreDetectorBlockServerComponent server, OreProbe ore)
    {
        var detector = server.Detector;
        if (detector == null)
        {
            Info($"    ore detector '{block.Name}': no detector component");
            return;
        }
        Info($"    ore detector '{block.Name}': blockWorking={block.Block.Working} enabled={detector.Enabled} " +
             $"subscribers={detector.SubscriberCount} range={detector.Range} filter={detector.Filter} " +
             $"broadcast={OreSources.Broadcasts(block)}");

        var watch = ore.Find(detector);
        if (watch == null) return;
        Info($"      detections now={watch.Deposits.Count} (added={watch.Added}, removed={watch.Removed})");
        foreach (var group in watch.Deposits.Values.GroupBy(d => d.Material?.ToString() ?? "?").OrderBy(g => g.Key))
            Info($"      {group.Key}: {group.Count()} deposit(s), first: {ShipReport.Describe(group.First())}");
    }

    public static void Resources(GridInfo info)
    {
        foreach (var block in info.Blocks)
        {
            // Batteries first: their component derives from the tank component.
            var store = block.Entity.TryGet<ResourceContainerInventoryComponent>()
                        ?? block.Entity.TryGet<ResourceContainerComponent>();
            if (store == null) continue;
            Info($"    store '{block.Name}' ({(store is ResourceContainerInventoryComponent ? "battery-type" : "tank-type")}): " +
                 $"resource={store.ResourceType} mode={store.Mode} charge={store.CurrentChargeValue}/{store.MaxChargeValue} " +
                 $"level={store.CurrentChargeLevel} flow={store.CurrentChargeFlowRate}");
        }
    }

    public static void Cargo(GridInfo info)
    {
        double mass = 0, max = 0;
        var count = 0;
        foreach (var block in info.Blocks)
        foreach (var component in block.Entity.Components)
        {
            if (component is not InventoryComponent inventory || component is ResourceContainerInventoryComponent) continue;
            var storage = CargoStorage.IsStorage(block);
            count++;
            mass += (double)inventory.Mass.Current;
            max += (double)inventory.Mass.Max;
            Info($"    inventory '{block.Name}': mass={inventory.Mass.Current}/{inventory.Mass.Max} fillRatio={inventory.GetFillRatio()} items={inventory.Items.Length} storageSpace={storage}");
        }
        Info($"    inventories total: {count}, mass={mass:0}/{max:0}");
        var space = CargoStorage.Read(info);
        Info($"    storage space: capacity={space.Capacity:0} stored={space.Stored:0} otherStored={space.OtherStored:0}");
    }

    private static string Vec(Vector3D v) => $"({v.X:0.0},{v.Y:0.0},{v.Z:0.0})";
}
