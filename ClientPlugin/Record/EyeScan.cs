using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Library.Utils;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Queries;
using Keen.VRage.Voxels.Components;
using Keen.VRage.Voxels.Definitions;

namespace ClientPlugin.Record;

/// <summary>
/// The "eyes": rays from the ship box centre in directions fixed to the ship, a part of them on each sample. For
/// every ray the first thing it hits is logged: rock with its material number, or a grid or other body.
/// </summary>
internal sealed class EyeScan
{
    public const int Rays = 1000;
    public const int RaysPerStep = 100;
    public const double Range = 80;

    private VoxelMaterialDefinitionPostProcessor materials;
    private int next;

    public HashSet<VoxelStorageComponentBase> Storages { get; } = new();

    /// <summary>
    /// "first index: results". A result is "-" (nothing), "distance:material number" (rock), "G distance" (grid) or "O
    /// distance" (other body).
    /// </summary>
    public string Step(Session session, GridInfo miner, Action<byte> sawMaterial)
    {
        materials ??= Singleton<DefinitionManager>.Instance.GetPostProcessor<VoxelMaterialDefinitionPostProcessor>();
        var physics = session.SessionComponents.Single<IPhysics>();
        var origin = ShipAccess.BoxCentre(miner.Grid);
        var orientation = ShipAccess.Transform(miner.Grid).Orientation;
        var line = new StringBuilder();
        line.Append(next).Append(':');
        for (var i = 0; i < RaysPerStep; i++)
        {
            var direction = Vector3.Transform(RayDirections.Get(next, Rays), orientation);
            line.Append(' ').Append(Cast(session, physics, miner.Grid, origin, direction * (float)Range, sawMaterial));
            next = (next + 1) % Rays;
        }
        return line.ToString();
    }

    private string Cast(Session session, IPhysics physics, CubeGridComponent miner, Vector3D from, Vector3 path,
        Action<byte> sawMaterial)
    {
        var hits = new Buffer<SweepQueryHit>();
        var skip = new Buffer<DEntity>();
        try
        {
            skip.Add(miner.Entity.DEntity);
            var args = new RayCastArgs { Position = from, Direction = path, IgnoredEntities = skip };
            physics.CastRay(hits, in args, default);
            ReadOnlySpan<SweepQueryHit> found = hits.Data;
            var nearest = double.MaxValue;
            var result = "-";
            foreach (var hit in found)
            {
                if (hit.Fraction < 0) continue;
                var entity = Entity.TryGetFromDataEntity((session.Scene, hit.Body));
                var rock = entity != null && RockRay.IsRock(entity);
                if (rock)
                {
                    // Every body along the ray is remembered, not only the nearest, so that none is left out of the map.
                    var storage = VoxelAccess.Storage(entity);
                    if (storage != null) Storages.Add(storage);
                }
                if (hit.Fraction >= nearest) continue;
                nearest = hit.Fraction;
                var distance = (hit.Fraction * Range).ToString("0.0", CultureInfo.InvariantCulture);
                if (rock)
                {
                    if (materials.TryGetMaterialFromQueryHit(in hit, out _))
                    {
                        var index = (byte)hit.ColliderUserData;
                        sawMaterial(index);
                        result = distance + ":" + index.ToString(CultureInfo.InvariantCulture);
                    }
                    else result = distance + ":?";
                }
                else result = (entity?.TryGet<CubeGridComponent>() != null ? "G" : "O") + distance;
            }
            return result;
        }
        finally
        {
            skip.Dispose();
            hits.Dispose();
        }
    }
}
