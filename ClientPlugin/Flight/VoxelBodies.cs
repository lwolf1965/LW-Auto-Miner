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
    private const float Range = 80;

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
        IPhysics physics = session.SessionComponents.Single<IPhysics>();
        Vector3D origin = ShipAccess.BoxCentre(miner);
        Quaternion orientation = ShipAccess.GridTransform(miner).Orientation;
        for (int i = 0; i < count; i++)
        {
            Add(physics, origin, Vector3.Transform(RayDirections.Get(next, Rays), orientation) * Range);
            next = (next + 1) % Rays;
        }
    }

    /// <summary>The bodies along one ray of any length.</summary>
    public void Cast(Vector3D from, Vector3D to) =>
        Add(session.SessionComponents.Single<IPhysics>(), from, WorldMath.Offset(from, to));

    private void Add(IPhysics physics, Vector3D from, Vector3 path)
    {
        using RayHits cast = RayHits.Ray(physics, miner.Entity, from, path);
        foreach (SweepQueryHit hit in cast.All)
        {
            if (hit.Fraction < 0) continue;
            Entity entity = RayHits.EntityOf(session, hit.Body);
            if (!RockRay.IsRock(entity)) continue;
            VoxelStorageComponentBase storage = VoxelAccess.Storage(entity);
            if (storage != null) Found.Add(storage);
        }
    }
}
