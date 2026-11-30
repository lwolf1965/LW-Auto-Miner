using Keen.Game2.Simulation.WorldObjects.Movement;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Constraints.Data;
using Keen.VRage.Physics.Data;

namespace ClientPlugin.Probe;

/// <summary>
/// Read only: what could hold a ship. Its parking brake blocks and what they are locked to, and the physics bodies
/// joined to it. The game computes no thrust for a ship joined by fixed joints to something static.
/// </summary>
internal static class ShipHolds
{
    private const int MaxBodies = 64;

    public static string Flags(Entity entity) =>
        $"{(entity.Data.Has<DynamicTag>() ? "dynamic" : "STATIC")}" +
        (entity.Data.Has<ConnectedToStaticEntity>() ? " CONNECTED-TO-STATIC" : "") +
        (entity.Data.Has<ConnectedToStaticEntitySessionComponent.StaticAnchorTag>() ? " static-anchor" : "") +
        (entity.Data.Has<ConnectedToStaticEntitySessionComponent.DisabledStaticAnchorTag>() ? " disabled-static-anchor" : "");

    public static List<string> Describe(Session session, CubeGridComponent start)
    {
        IPhysics physics = session.SessionComponents.Single<IPhysics>();
        List<string> lines = new();
        Queue<Entity> queue = new();
        HashSet<Entity> seen = new() { start.Entity };
        queue.Enqueue(start.Entity);
        while (queue.Count > 0)
        {
            Entity body = queue.Dequeue();
            StringBuilder line = new($"BODY {Name(body)}: {Flags(body)}");
            if (body.TryGet<CubeGridComponent>() is { } grid) line.Append($", parking={grid.ParkingState}{Brakes(grid)}");

            // An asteroid or a static body is where a chain ends: its other joints are not followed.
            if (physics.HasBody(body.DEntity) && (body == start.Entity || body.Data.Has<DynamicTag>()))
            {
                HashSet<DEntity> unknown = new();
                List<Entity> all = Joined<IConstraintData>(session, physics, body, unknown, any: true);
                List<Entity> fixedTo = Joined<IFixedConstraint>(session, physics, body, unknown);
                List<Entity> sharedWith = Joined<ISharedMotionConstraint>(session, physics, body, unknown);
                if (unknown.Count > 0) line.Append($"; joined bodies without an entity: {unknown.Count}");
                line.Append("; joined to: ").Append(all.Count == 0 ? "nothing" : string.Join(", ", all.Select(other =>
                    Name(other) + (fixedTo.Contains(other) ? " [fixed]" : "") + (sharedWith.Contains(other) ? " [shared]" : ""))
                    .OrderBy(text => text, StringComparer.Ordinal)));
                foreach (Entity other in all)
                {
                    if (seen.Count < MaxBodies && seen.Add(other)) queue.Enqueue(other);
                }
            }
            lines.Add(line.ToString());
        }
        return lines;
    }

    private static string Brakes(CubeGridComponent grid)
    {
        StringBuilder text = new();
        int count = 0;
        foreach (IParkingBrake brake in grid.ParkingBrakes)
        {
            count++;
            if (!brake.IsParked && !brake.CanPark) continue;
            Entity block = (brake as Component)?.Entity;
            text.Append($" {{brake '{(block == null ? "?" : Name(block))}' parked={brake.IsParked} canPark={brake.CanPark} " +
                        $"onParkingKey={brake.IsParkingControlEnabled}" +
                        (brake.EntityParkedOn is { } on ? $" on {Name(on)} ({Flags(on)})" : "") + "}");
        }
        return $", brake blocks={count}{text}";
    }

    private static List<Entity> Joined<T>(Session session, IPhysics physics, Entity body, HashSet<DEntity> unknown,
        bool any = false)
        where T : IConstraintData
    {
        Buffer<DEntity> found = new();
        try
        {
            if (any) physics.GetDirectlyConnectedBodies(body.DEntity, found);
            else physics.GetDirectlyConnectedBodies<T>(body.DEntity, found);
            List<Entity> list = new();
            ReadOnlySpan<DEntity> data = found.Data;
            foreach (DEntity id in data)
            {
                Entity other = Entity.TryGetFromDataEntity((session.Scene, id));
                if (other == null) unknown.Add(id);
                else if (!list.Contains(other)) list.Add(other);
            }
            return list;
        }
        finally
        {
            found.Dispose();
        }
    }

    public static string Name(Entity entity)
    {
        if (entity.TryGet<CubeGridComponent>() is { } grid) return $"grid '{grid.DisplayName.EvaluateText()}'";
        if (entity.TryGet<FunctionalBlockComponent>() is { } block)
            return $"block '{block.DisplayName.EvaluateText()}' of grid '{block.Grid?.DisplayName.EvaluateText()}'";
        return VoxelAccess.Storage(entity) != null ? $"asteroid {entity}" : entity.ToString();
    }
}
