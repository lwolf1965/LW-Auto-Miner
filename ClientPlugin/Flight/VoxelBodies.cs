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

    /// <summary>
    /// The bodies along a drill line, as far as it goes: the rays above reach 80 m only, and the ore may lie in a body
    /// beyond that, which the drilling would never find. One ray along the line, four more round it.
    /// </summary>
    /// <param name="spread">How far from the line the four side rays run, in m.</param>
    public void CastAlong(Vector3D from, Vector3 direction, double length, double spread)
    {
        Vector3 across = Vector3.Normalize(Math.Abs(direction.Y) < 0.9f ? Vector3.Cross(direction, new Vector3(0, 1, 0))
            : Vector3.Cross(direction, new Vector3(1, 0, 0)));
        Vector3 up = Vector3.Cross(direction, across);
        Vector3D end = from + (Vector3D)(direction * (float)length);
        Cast(from, end);
        foreach ((float a, float b) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
        {
            Vector3D side = (Vector3D)((across * a + up * b) * (float)spread);
            Cast(from + side, end + side);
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
