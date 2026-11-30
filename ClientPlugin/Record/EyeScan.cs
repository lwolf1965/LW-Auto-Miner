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
        IPhysics physics = session.SessionComponents.Single<IPhysics>();
        Vector3D origin = ShipAccess.BoxCentre(miner.Grid);
        Quaternion orientation = ShipAccess.GridTransform(miner.Grid).Orientation;
        StringBuilder line = new();
        line.Append(next).Append(':');
        for (int i = 0; i < RaysPerStep; i++)
        {
            Vector3 direction = Vector3.Transform(RayDirections.Get(next, Rays), orientation);
            line.Append(' ').Append(Cast(session, physics, miner.Grid, origin, direction * (float)Range, sawMaterial));
            next = (next + 1) % Rays;
        }
        return line.ToString();
    }

    private string Cast(Session session, IPhysics physics, CubeGridComponent miner, Vector3D from, Vector3 path,
        Action<byte> sawMaterial)
    {
        using RayHits cast = RayHits.Ray(physics, miner.Entity, from, path);
        double nearest = double.MaxValue;
        string result = "-";
        foreach (SweepQueryHit hit in cast.All)
        {
            if (hit.Fraction < 0) continue;
            Entity entity = RayHits.EntityOf(session, hit.Body);
            bool rock = RockRay.IsRock(entity);
            if (rock) Remember(entity);
            if (hit.Fraction >= nearest) continue;
            nearest = hit.Fraction;
            string distance = (hit.Fraction * Range).ToString("0.0", CultureInfo.InvariantCulture);
            if (rock) result = distance + ":" + Material(hit, sawMaterial);
            else result = (entity?.TryGet<CubeGridComponent>() != null ? "G" : "O") + distance;
        }
        return result;
    }

    /// <summary>Every body along a ray is kept, not only the nearest, so that none is left out of the map.</summary>
    private void Remember(Entity entity)
    {
        VoxelStorageComponentBase storage = VoxelAccess.Storage(entity);
        if (storage != null) Storages.Add(storage);
    }

    /// <summary>The material number at a hit on rock; "?" when the game cannot tell.</summary>
    private string Material(in SweepQueryHit hit, Action<byte> sawMaterial)
    {
        if (!materials.TryGetMaterialFromQueryHit(in hit, out _)) return "?";
        byte index = (byte)hit.ColliderUserData;
        sawMaterial(index);
        return index.ToString(CultureInfo.InvariantCulture);
    }
}
