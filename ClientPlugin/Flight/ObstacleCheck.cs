using Keen.VRage.Core;
using System;
using System.Collections.Generic;
using ClientPlugin.Localization;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.FloatingObjects;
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

internal readonly record struct Obstacle(string Name, double Distance, bool IsRock, string Parts);

/// <summary>
/// One look ahead: the nearest thing that can be in the way (rock, grid or unknown), the nearest rock, loose item and
/// player. Players and loose items are never in the way.
/// </summary>
internal readonly record struct Sighting(Obstacle? InTheWay, double? Rock, double? Loose, double? Player);

/// <summary>
/// 3 x 3 thin rays from the leading face of the ship box. Something thin can pass between them. The probe's box cast is
/// not used: it gave wrong distances next to the dock.
/// </summary>
internal sealed class ObstacleCheck
{
    private readonly Session session;
    private readonly IPhysics physics;
    private readonly CubeGridComponent miner;
    private readonly HashSet<CubeGridComponent> ignored;

    private const int FullLookEvery = 6;
    private int looks;

    public ObstacleCheck(Session session, CubeGridComponent miner, IEnumerable<CubeGridComponent> ignoredGrids)
    {
        this.session = session;
        this.miner = miner;
        physics = session.SessionComponents.Single<IPhysics>();
        ignored = new HashSet<CubeGridComponent>(ignoredGrids);
    }

    /// <summary>
    /// What is within <paramref name="range"/> metres of the face that points along <paramref name="localAxis"/>,
    /// looking in <paramref name="worldDirection"/>.
    /// </summary>
    public Sighting Find(Vector3 localAxis, Vector3 worldDirection, double range)
    {
        Sighting seen = new();
        // The dense look costs up to 49 rays: every few looks; the 3 x 3 rays in between.
        dense = looks++ % FullLookEvery == 0;
        // A slanted move leads with more than one face of the box.
        foreach (Vector3 face in ShipAxes.PartsOf(localAxis)) LookFrom(face, worldDirection, range, ref seen);
        return seen;
    }

    private bool dense;

    private void LookFrom(Vector3 localAxis, Vector3 worldDirection, double range, ref Sighting seen)
    {
        DEntityContext data = miner.Entity.Data;
        if (!data.Has<BoundingBoxData>()) throw new InvalidOperationException("miner has no bounding box");
        BoundingBox bounds = data.Get<BoundingBoxData>().BoundingBox;
        Vector3 half = bounds.Size * 0.5f;
        WorldTransform transform = ShipAccess.GridTransform(miner);

        (Vector3 sideA, Vector3 sideB) = ShipAxes.SideAxes(localAxis);
        Vector3 face = bounds.Center + localAxis * MathF.Abs(Vector3.Dot(half, localAxis));
        Vector3 path = worldDirection * (float)range;

        float halfA = MathF.Abs(Vector3.Dot(half, sideA)), halfB = MathF.Abs(Vector3.Dot(half, sideB));
        int countA = RayCount.Across(halfA, dense), countB = RayCount.Across(halfB, dense);
        for (int a = 0; a < countA; a++)
        for (int b = 0; b < countB; b++)
        {
            float fa = -1 + 2f * a / (countA - 1), fb = -1 + 2f * b / (countB - 1);
            Vector3 offset = sideA * (halfA * fa * 0.95f) + sideB * (halfB * fb * 0.95f);
            Vector3D start = transform.ToWorld(face + offset);
            Cast(start, path, range, ref seen);
        }
    }

    private void Cast(Vector3D from, Vector3 path, double range, ref Sighting seen)
    {
        using RayHits cast = RayHits.Ray(physics, miner.Entity, from, path);
        foreach (SweepQueryHit hit in cast.All)
        {
            if (hit.Fraction < 0) continue;
            seen = With(seen, RayHits.EntityOf(session, hit.Body), hit.Fraction * range);
        }
    }

    /// <summary>What was seen, with one more thing hit at a distance.</summary>
    private Sighting With(Sighting seen, Entity entity, double distance)
    {
        CubeGridComponent grid = entity?.TryGet<CubeGridComponent>();
        if (grid != null && ignored.Contains(grid)) return seen;
        if (grid == null && (entity.FirstPart<CharacterPhysicsEntityComponent>() != null ||
                             entity.FirstPart<CharacterComponent>() != null))
            return seen with { Player = GapRules.Nearer(seen.Player, distance) };
        if (grid == null && entity.FirstPart<FloatingObjectComponent>() != null)
            return seen with { Loose = GapRules.Nearer(seen.Loose, distance) };

        bool isRock = grid == null && RockRay.IsRock(entity);
        if (isRock) seen = seen with { Rock = GapRules.Nearer(seen.Rock, distance) };
        if (seen.InTheWay is { } nearer && distance >= nearer.Distance) return seen;
        string name = grid != null ? grid.DisplayName.EvaluateText()
            : entity == null ? UiTexts.Current.UnknownObject : UiTexts.Current.TerrainOrObject;
        return seen with { InTheWay = new Obstacle(name, distance, isRock, entity?.PartNames(8) ?? "no entity") };
    }
}
