using ClientPlugin.Flight;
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
/// Read only. Compares two ways to see obstacles: the game's Sensor block and the plugin's own ray and box queries.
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

    public static void Orientation(GridInfo miner)
    {
        WorldTransform transform = EntityTransformFunctions.GetWorldTransform(miner.Grid.Entity.Data);
        Info($"    orientation={transform.Orientation}");
        foreach (BlockInfo block in miner.Blocks)
        {
            ConnectorComponent connector = block.Entity.TryGet<ConnectorComponent>();
            if (connector == null) continue;
            Vector3 forward = connector.WorldSpacePivotTransform.Orientation.GetForward();
            (string Name, Vector3 Local) best = Directions
                .OrderByDescending(d => Vector3.Dot(Vector3.Transform(d.Local, transform.Orientation), forward)).First();
            float dot = Vector3.Dot(Vector3.Transform(best.Local, transform.Orientation), forward);
            Info($"    connector '{block.Name}' connected={connector.IsConnected} faces ship-{best.Name} (match {dot:0.00})");
        }
    }

    /// <summary>Sensor blocks: settings, the yes/no result, and the bodies inside the detection box.</summary>
    public static List<string> Sensors(Session session, GridInfo miner)
    {
        List<string> lines = new();
        foreach (BlockInfo block in miner.Blocks)
        {
            SensorComponent sensor = block.Entity.TryGet<SensorComponent>();
            if (sensor == null) continue;
            BoundingBox box = sensor.GetDetectionBox();
            lines.Add($"sensor '{block.Name}': working={block.Block.Working} grids={sensor.DetectsGrids} terrain={sensor.DetectsTerrain} " +
                      $"detected={sensor.IsEntityDetected} boxSize={box.Size} boxCenter={box.Center} maxExtents={sensor.Definition.MaxDetectionBoxSize}");

            DEntityContext data = block.Entity.Data;
            if (!data.Has<TriggerEntityData>())
            {
                lines.Add("  inside: (no trigger data; is the sensor switched on and working?)");
                continue;
            }
            List<string> names = new();
            TriggerEntityData trigger = data.Get<TriggerEntityData>();
            foreach (DEntity body in trigger.OverlappingEntities)
                names.Add(Describe(session, body, miner));
            lines.Add(names.Count == 0
                ? "  inside: nothing"
                : "  inside: " + string.Join("; ", names.GroupBy(n => n).Select(g => $"{g.Key} x{g.Count()}").OrderBy(n => n)));
        }
        if (lines.Count == 0) lines.Add("no sensor block on this miner");
        return lines;
    }

    public static List<string> Paths(Session session, GridInfo miner)
    {
        List<string> lines = new();
        IPhysics physics = session.SessionComponents.Single<IPhysics>();
        DEntityContext data = miner.Grid.Entity.Data;
        WorldTransform transform = EntityTransformFunctions.GetWorldTransform(data);

        if (!data.Has<BoundingBoxData>())
        {
            lines.Add("paths: the grid has no BoundingBoxData");
            return lines;
        }
        BoundingBox bounds = data.Get<BoundingBoxData>().BoundingBox;
        lines.Add($"ship box: size={bounds.Size} center={bounds.Center} (assumed to be in ship coordinates); range {RangeMeters:0} m");

        Vector3D center = transform.ToWorld(bounds.Center);
        BoxColliderArgs boxArgs = new(bounds.Size * 0.5f);
        using IPhysicsCollider collider = physics.AllocateCollider(in boxArgs);

        foreach ((string name, Vector3 local) in Directions)
        {
            Vector3 path = Vector3.Transform(local, transform.Orientation) * RangeMeters;
            string ray = Ray(session, physics, miner, center, path);
            string sweep = Sweep(session, physics, miner, new WorldTransform(center, transform.Orientation), path, collider);
            lines.Add($"{name}: ray -> {ray} | ship box -> {sweep}");
        }
        return lines;
    }

    private static string Ray(Session session, IPhysics physics, GridInfo miner, Vector3D from, Vector3 path)
    {
        using RayHits cast = RayHits.Ray(physics, miner.Grid.Entity, from, path);
        return Summarize(session, miner, cast.All);
    }

    private static string Sweep(Session session, IPhysics physics, GridInfo miner, WorldTransform from, Vector3 path, IPhysicsCollider collider)
    {
        using RayHits cast = RayHits.Shape(physics, miner.Grid.Entity, from, path, collider);
        return Summarize(session, miner, cast.All);
    }

    private static string Summarize(Session session, GridInfo miner, ReadOnlySpan<SweepQueryHit> hits)
    {
        Dictionary<string, double> nearest = new();
        foreach (SweepQueryHit hit in hits)
        {
            string name = Describe(session, hit.Body, miner);
            if (name == Self) continue;
            if (!nearest.TryGetValue(name, out double fraction) || hit.Fraction < fraction) nearest[name] = hit.Fraction;
        }
        return nearest.Count == 0
            ? "clear"
            : string.Join(", ", nearest.OrderBy(p => p.Value).Take(HitsPerDirection).Select(p => $"{p.Key} at {p.Value * RangeMeters:0} m"));
    }

    private const string Self = "(own ship)";

    private static string Describe(Session session, DEntity body, GridInfo miner)
    {
        Entity entity = RayHits.EntityOf(session, body);
        if (entity == null) return "(unknown body)";
        CubeGridComponent grid = entity.TryGet<CubeGridComponent>();
        if (grid != null) return grid == miner.Grid ? Self : $"grid '{grid.DisplayName.EvaluateText()}'";
        // Not a grid: name it by its component types, so the log shows what terrain looks like.
        return "non-grid [" + entity.PartNames(4) + "]";
    }
}
