using ClientPlugin.Flight;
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

    public Result Cast(Vector3D from, Vector3D to)
    {
        Vector3 path = WorldMath.Offset(from, to);
        double length = (to - from).Length();
        using RayHits cast = RayHits.Ray(physics, miner.Entity, from, path);
        double? nearest = null;
        int rockHits = 0;
        foreach (SweepQueryHit hit in cast.All)
        {
            if (hit.Fraction < 0) continue;
            if (!IsRock(RayHits.EntityOf(session, hit.Body))) continue;
            rockHits++;
            double distance = hit.Fraction * length;
            if (nearest is null || distance < nearest) nearest = distance;
        }
        return new Result(nearest, cast.All.Length, rockHits);
    }

    public static bool IsRock(Entity entity) => entity.FirstPart<VoxelPhysicsComponent>() != null;
}
