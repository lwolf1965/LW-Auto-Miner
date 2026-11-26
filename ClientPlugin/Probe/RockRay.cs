using System;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Queries;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Probe;

/// <summary>A thin read-only ray that only counts hits on voxels (rock). Grids, characters and objects are skipped.</summary>
internal sealed class RockRay
{
    private readonly Session session;
    private readonly IPhysics physics;
    private readonly CubeGridComponent miner;

    public RockRay(Session session, CubeGridComponent miner)
    {
        this.session = session;
        this.miner = miner;
        physics = session.SessionComponents.Single<IPhysics>();
    }

    /// <summary>
    /// <paramref name="Rock"/> = distance to the first rock, or null. The hit counts show whether the ray found
    /// anything at all, so that a wrong "clear" can be seen in the log.
    /// </summary>
    internal readonly record struct Result(double? Rock, int AllHits, int RockHits);

    /// <summary>Casts from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public Result Cast(Vector3D from, Vector3D to)
    {
        var path = (Vector3)(to - from);
        var length = (to - from).Length();
        var hits = new Buffer<SweepQueryHit>();
        var skip = new Buffer<DEntity>();
        try
        {
            skip.Add(miner.Entity.DEntity);
            var args = new RayCastArgs { Position = from, Direction = path, IgnoredEntities = skip };
            physics.CastRay(hits, in args, default);
            ReadOnlySpan<SweepQueryHit> found = hits.Data;
            double? nearest = null;
            var rockHits = 0;
            foreach (var hit in found)
            {
                if (hit.Fraction < 0) continue;
                if (!IsRock(Entity.TryGetFromDataEntity((session.Scene, hit.Body)))) continue;
                rockHits++;
                var distance = hit.Fraction * length;
                if (nearest is null || distance < nearest) nearest = distance;
            }
            return new Result(nearest, found.Length, rockHits);
        }
        finally
        {
            skip.Dispose();
            hits.Dispose();
        }
    }

    /// <summary>
    /// Looks through the entity's component list, as the older obstacle probe does when it names a body. The first
    /// version asked the entity for the component by type and reported no rock at all, even next to rock.
    /// </summary>
    public static bool IsRock(Entity entity)
    {
        if (entity == null) return false;
        foreach (var component in entity.Components)
        {
            if (component is VoxelPhysicsComponent) return true;
        }
        return false;
    }
}
