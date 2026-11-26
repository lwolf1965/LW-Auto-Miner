using System;
using System.Collections.Generic;
using System.Linq;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Colliders;
using Keen.VRage.Physics.Queries;
using Keen.VRage.Physics.Triggers;
using static ClientPlugin.Probe.ProbeLog;

namespace ClientPlugin.Probe;

/// <summary>
/// "Can the miner see what is in its way?" Two ways are compared:
/// the game's Sensor block (what it reports and what is inside its box), and the plugin's own physics queries
/// along the miner's six directions (a thin ray, and a box as large as the ship swept along the path).
/// Queries only read the world.
/// </summary>
internal static class ObstacleProbe
{
    private const float RangeMeters = 200;
    private const int HitsPerDirection = 3;

    private static readonly (string Name, Vector3 Local)[] Directions =
    {
        ("forward", new Vector3(0, 0, -1)), ("backward", new Vector3(0, 0, 1)),
        ("left", new Vector3(-1, 0, 0)), ("right", new Vector3(1, 0, 0)),
        ("up", new Vector3(0, 1, 0)), ("down", new Vector3(0, -1, 0)),
    };

    /// <summary>Which way the ship is turned, and which of its directions each connector faces.</summary>
    public static void Orientation(GridInfo miner)
    {
        var transform = EntityTransformFunctions.GetWorldTransform(miner.Grid.Entity.Data);
        Info($"    orientation={transform.Orientation}");
        foreach (var block in miner.Blocks)
        {
            var connector = block.Entity.TryGet<ConnectorComponent>();
            if (connector == null) continue;
            var forward = connector.WorldSpacePivotTransform.Orientation.GetForward();
            var best = Directions.OrderByDescending(d => Vector3.Dot(Vector3.Transform(d.Local, transform.Orientation), forward)).First();
            var dot = Vector3.Dot(Vector3.Transform(best.Local, transform.Orientation), forward);
            Info($"    connector '{block.Name}' connected={connector.IsConnected} faces ship-{best.Name} (match {dot:0.00})");
        }
    }

    /// <summary>Sensor blocks: settings, the yes/no result, and the bodies inside the detection box.</summary>
    public static List<string> Sensors(Session session, GridInfo miner)
    {
        var lines = new List<string>();
        foreach (var block in miner.Blocks)
        {
            var sensor = block.Entity.TryGet<SensorComponent>();
            if (sensor == null) continue;
            var box = sensor.GetDetectionBox();
            lines.Add($"sensor '{block.Name}': working={block.Block.Working} grids={sensor.DetectsGrids} terrain={sensor.DetectsTerrain} " +
                      $"detected={sensor.IsEntityDetected} boxSize={box.Size} boxCenter={box.Center} maxExtents={sensor.Definition.MaxDetectionBoxSize}");

            var data = block.Entity.Data;
            if (!data.Has<TriggerEntityData>())
            {
                lines.Add("  inside: (no trigger data; is the sensor switched on and working?)");
                continue;
            }
            var names = new List<string>();
            var trigger = data.Get<TriggerEntityData>();
            foreach (var body in trigger.OverlappingEntities)
                names.Add(Describe(session, body, miner));
            lines.Add(names.Count == 0
                ? "  inside: nothing"
                : "  inside: " + string.Join("; ", names.GroupBy(n => n).Select(g => $"{g.Key} x{g.Count()}").OrderBy(n => n)));
        }
        if (lines.Count == 0) lines.Add("no sensor block on this miner");
        return lines;
    }

    /// <summary>For each ship direction: what a thin ray and a ship-sized box would hit within the range.</summary>
    public static List<string> Paths(Session session, GridInfo miner)
    {
        var lines = new List<string>();
        var physics = session.SessionComponents.Single<IPhysics>();
        var data = miner.Grid.Entity.Data;
        var transform = EntityTransformFunctions.GetWorldTransform(data);

        if (!data.Has<BoundingBoxData>())
        {
            lines.Add("paths: the grid has no BoundingBoxData");
            return lines;
        }
        var bounds = data.Get<BoundingBoxData>().BoundingBox;
        lines.Add($"ship box: size={bounds.Size} center={bounds.Center} (assumed to be in ship coordinates); range {RangeMeters:0} m");

        var center = transform.Position + (Vector3D)Vector3.Transform(bounds.Center, transform.Orientation);
        var boxArgs = new BoxColliderArgs(bounds.Size * 0.5f);
        using var collider = physics.AllocateCollider(in boxArgs);

        foreach (var (name, local) in Directions)
        {
            var path = Vector3.Transform(local, transform.Orientation) * RangeMeters;
            var ray = Ray(session, physics, miner, center, path);
            var sweep = Sweep(session, physics, miner, new WorldTransform(center, transform.Orientation), path, collider);
            lines.Add($"{name}: ray -> {ray} | ship box -> {sweep}");
        }
        return lines;
    }

    private static string Ray(Session session, IPhysics physics, GridInfo miner, Vector3D from, Vector3 path)
    {
        var hits = new Buffer<SweepQueryHit>();
        var ignored = new Buffer<DEntity>();
        try
        {
            ignored.Add(miner.Grid.Entity.DEntity);
            var args = new RayCastArgs { Position = from, Direction = path, IgnoredEntities = ignored };
            physics.CastRay(hits, in args, default);
            return Summarize(session, miner, hits.Data);
        }
        finally
        {
            ignored.Dispose();
            hits.Dispose();
        }
    }

    private static string Sweep(Session session, IPhysics physics, GridInfo miner, WorldTransform from, Vector3 path, IPhysicsCollider collider)
    {
        var hits = new Buffer<SweepQueryHit>();
        var ignored = new Buffer<DEntity>();
        try
        {
            ignored.Add(miner.Grid.Entity.DEntity);
            var args = new ColliderCastArgs(from, path, collider) { Transform = from, Direction = path, Collider = collider, IgnoredEntities = ignored };
            physics.CastCollider(hits, in args, default);
            return Summarize(session, miner, hits.Data);
        }
        finally
        {
            ignored.Dispose();
            hits.Dispose();
        }
    }

    /// <summary>The nearest hit of each distinct thing, closest first.</summary>
    private static string Summarize(Session session, GridInfo miner, ReadOnlySpan<SweepQueryHit> hits)
    {
        var nearest = new Dictionary<string, double>();
        foreach (var hit in hits)
        {
            var name = Describe(session, hit.Body, miner);
            if (name == Self) continue;
            if (!nearest.TryGetValue(name, out var fraction) || hit.Fraction < fraction) nearest[name] = hit.Fraction;
        }
        return nearest.Count == 0
            ? "clear"
            : string.Join(", ", nearest.OrderBy(p => p.Value).Take(HitsPerDirection).Select(p => $"{p.Key} at {p.Value * RangeMeters:0} m"));
    }

    private const string Self = "(own ship)";

    private static string Describe(Session session, DEntity body, GridInfo miner)
    {
        var entity = Entity.TryGetFromDataEntity((session.Scene, body));
        if (entity == null) return "(unknown body)";
        var grid = entity.TryGet<CubeGridComponent>();
        if (grid != null) return grid == miner.Grid ? Self : $"grid '{grid.DisplayName.EvaluateText()}'";
        // Not a grid: name it by its component types, so the log shows what terrain looks like.
        var types = new List<string>();
        foreach (var component in entity.Components)
        {
            types.Add(component.GetType().Name);
            if (types.Count == 4) break;
        }
        return "non-grid [" + string.Join(",", types) + "]";
    }
}
