using System;
using System.Collections.Generic;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Physics.Colliders;
using Keen.VRage.Physics.Triggers;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Queries;

namespace ClientPlugin.Flight;

internal readonly record struct Obstacle(string Name, double Distance, bool IsRock);

/// <summary>
/// A 3 x 3 pattern of thin rays from the leading face of the ship box along the flight line. Something thin can
/// pass between the rays. The ship-box cast of the probe is not used (it returned wrong distances next to the dock).
/// </summary>
internal sealed class ObstacleCheck
{
    private readonly Session session;
    private readonly IPhysics physics;
    private readonly CubeGridComponent miner;
    private readonly HashSet<CubeGridComponent> ignored;

    public ObstacleCheck(Session session, CubeGridComponent miner, IEnumerable<CubeGridComponent> ignoredGrids)
    {
        this.session = session;
        this.miner = miner;
        physics = session.SessionComponents.Single<IPhysics>();
        ignored = new HashSet<CubeGridComponent>(ignoredGrids);
    }

    /// <summary>
    /// The nearest thing within <paramref name="range"/> metres of the face that points along
    /// <paramref name="localAxis"/>, looking in <paramref name="worldDirection"/>, or null.
    /// </summary>
    public Obstacle? Find(Vector3 localAxis, Vector3 worldDirection, double range)
    {
        var data = miner.Entity.Data;
        if (!data.Has<BoundingBoxData>()) throw new System.InvalidOperationException("miner has no bounding box");
        var bounds = data.Get<BoundingBoxData>().BoundingBox;
        var half = bounds.Size * 0.5f;
        var transform = ShipAccess.Transform(miner);

        var (sideA, sideB) = ShipAxes.SideAxes(localAxis);
        var face = bounds.Center + localAxis * System.MathF.Abs(Vector3.Dot(half, localAxis));
        var path = worldDirection * (float)range;

        Obstacle? nearest = null;
        for (var a = -1; a <= 1; a++)
        for (var b = -1; b <= 1; b++)
        {
            var offset = sideA * (Vector3.Dot(half, sideA) * a * 0.95f) + sideB * (Vector3.Dot(half, sideB) * b * 0.95f);
            var start = transform.Position + (Vector3D)Vector3.Transform(face + offset, transform.Orientation);
            Cast(start, path, range, ref nearest);
        }
        return nearest;
    }

    private void Cast(Vector3D from, Vector3 path, double range, ref Obstacle? nearest)
    {
        var hits = new Buffer<SweepQueryHit>();
        var skip = new Buffer<DEntity>();
        try
        {
            skip.Add(miner.Entity.DEntity);
            var args = new RayCastArgs { Position = from, Direction = path, IgnoredEntities = skip };
            physics.CastRay(hits, in args, default);
            ReadOnlySpan<SweepQueryHit> found = hits.Data;
            foreach (var hit in found)
            {
                if (hit.Fraction < 0) continue;
                var distance = hit.Fraction * range;
                if (nearest.HasValue && distance >= nearest.Value.Distance) continue;
                var entity = Entity.TryGetFromDataEntity((session.Scene, hit.Body));
                var grid = entity?.TryGet<CubeGridComponent>();
                if (grid != null && ignored.Contains(grid)) continue;
                var name = grid != null ? grid.DisplayName.EvaluateText() : entity == null ? "unknown object" : "terrain or object";
                nearest = new Obstacle(name, distance, RockRay.IsRock(entity));
            }
        }
        finally
        {
            skip.Dispose();
            hits.Dispose();
        }
    }
}
