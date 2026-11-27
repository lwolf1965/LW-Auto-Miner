using System;
using System.Collections.Generic;
using ClientPlugin.Probe;
using ClientPlugin.Record;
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

namespace ClientPlugin.Flight;

/// <summary>
/// The asteroid bodies around a ship, found with rays in all directions (one asteroid can be several bodies). Every
/// body along a ray counts. Bodies once found are kept.
/// </summary>
internal sealed class VoxelBodies
{
    public const int Rays = 1000;
    private const double Range = 80;

    private readonly Session session;
    private readonly CubeGridComponent miner;
    private int next;

    public VoxelBodies(Session session, CubeGridComponent miner)
    {
        this.session = session;
        this.miner = miner;
    }

    public HashSet<VoxelStorageComponentBase> Found { get; } = new();

    /// <summary>Casts the next <paramref name="count"/> rays of the full round.</summary>
    public void Scan(int count)
    {
        var physics = session.SessionComponents.Single<IPhysics>();
        var origin = ShipAccess.BoxCentre(miner);
        var orientation = ShipAccess.Transform(miner).Orientation;
        for (var i = 0; i < count; i++)
        {
            Cast(physics, origin, Vector3.Transform(RayDirections.Get(next, Rays), orientation) * (float)Range);
            next = (next + 1) % Rays;
        }
    }

    private void Cast(IPhysics physics, Vector3D from, Vector3 path)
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
                var entity = Entity.TryGetFromDataEntity((session.Scene, hit.Body));
                if (!RockRay.IsRock(entity)) continue;
                var storage = VoxelAccess.Storage(entity);
                if (storage != null) Found.Add(storage);
            }
        }
        finally
        {
            skip.Dispose();
            hits.Dispose();
        }
    }
}
