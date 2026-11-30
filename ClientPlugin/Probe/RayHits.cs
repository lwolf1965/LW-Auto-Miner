using Keen.VRage.Core;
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
using System;

namespace ClientPlugin.Probe;

/// <summary>
/// What one read-only cast through the physics world hit, the casting grid left out. The hits can be read until this is
/// disposed.
/// </summary>
internal ref struct RayHits
{
    private Buffer<SweepQueryHit> hits;
    private Buffer<DEntity> ignored;

    public ReadOnlySpan<SweepQueryHit> All => hits.Data;

    /// <summary>A thin ray from a place along a path; a hit's fraction is its share of the path.</summary>
    public static RayHits Ray(IPhysics physics, Entity own, Vector3D from, Vector3 path)
    {
        RayHits result = Ignoring(own);
        RayCastArgs args = new() { Position = from, Direction = path, IgnoredEntities = result.ignored };
        try
        {
            physics.CastRay(result.hits, in args, default);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        return result;
    }

    /// <summary>A shape moved from a pose along a path.</summary>
    public static RayHits Shape(IPhysics physics, Entity own, WorldTransform from, Vector3 path, IPhysicsCollider collider)
    {
        RayHits result = Ignoring(own);
        ColliderCastArgs args = new(from, path, collider)
        {
            Transform = from, Direction = path, Collider = collider, IgnoredEntities = result.ignored
        };
        try
        {
            physics.CastCollider(result.hits, in args, default);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        return result;
    }

    private static RayHits Ignoring(Entity own)
    {
        RayHits result = new() { hits = new Buffer<SweepQueryHit>(), ignored = new Buffer<DEntity>() };
        result.ignored.Add(own.DEntity);
        return result;
    }

    /// <summary>The entity that was hit; null when the physics body has none.</summary>
    public static Entity EntityOf(Session session, DEntity body) => Entity.TryGetFromDataEntity((session.Scene, body));

    public void Dispose()
    {
        ignored.Dispose();
        hits.Dispose();
    }
}
