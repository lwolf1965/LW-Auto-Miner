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
        var data = miner.Entity.Data;
        if (!data.Has<BoundingBoxData>()) throw new System.InvalidOperationException("miner has no bounding box");
        var bounds = data.Get<BoundingBoxData>().BoundingBox;
        var half = bounds.Size * 0.5f;
        var transform = ShipAccess.Transform(miner);

        var (sideA, sideB) = ShipAxes.SideAxes(localAxis);
        var face = bounds.Center + localAxis * System.MathF.Abs(Vector3.Dot(half, localAxis));
        var path = worldDirection * (float)range;

        var seen = new Sighting();
        for (var a = -1; a <= 1; a++)
        for (var b = -1; b <= 1; b++)
        {
            var offset = sideA * (Vector3.Dot(half, sideA) * a * 0.95f) + sideB * (Vector3.Dot(half, sideB) * b * 0.95f);
            var start = transform.Position + (Vector3D)Vector3.Transform(face + offset, transform.Orientation);
            Cast(start, path, range, ref seen);
        }
        return seen;
    }

    private void Cast(Vector3D from, Vector3 path, double range, ref Sighting seen)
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
                var entity = Entity.TryGetFromDataEntity((session.Scene, hit.Body));
                var grid = entity?.TryGet<CubeGridComponent>();
                if (grid != null && ignored.Contains(grid)) continue;
                if (grid == null && (Has<CharacterPhysicsEntityComponent>(entity) || Has<CharacterComponent>(entity)))
                {
                    seen = seen with { Player = GapRules.Nearer(seen.Player, distance) };
                    continue;
                }
                if (grid == null && Has<FloatingObjectComponent>(entity))
                {
                    seen = seen with { Loose = GapRules.Nearer(seen.Loose, distance) };
                    continue;
                }
                var isRock = grid == null && RockRay.IsRock(entity);
                if (isRock) seen = seen with { Rock = GapRules.Nearer(seen.Rock, distance) };
                if (seen.InTheWay is { } nearer && distance >= nearer.Distance) continue;
                var name = grid != null ? grid.DisplayName.EvaluateText()
                    : entity == null ? UiTexts.Current.UnknownObject : UiTexts.Current.TerrainOrObject;
                seen = seen with { InTheWay = new Obstacle(name, distance, isRock, Parts(entity)) };
            }
        }
        finally
        {
            skip.Dispose();
            hits.Dispose();
        }
    }

    private static bool Has<TComponent>(Entity entity)
    {
        if (entity == null) return false;
        foreach (var component in entity.Components)
        {
            if (component is TComponent) return true;
        }
        return false;
    }

    /// <summary>For the log, so an unexpected obstacle can be named later.</summary>
    private static string Parts(Entity entity)
    {
        if (entity == null) return "no entity";
        var types = new List<string>();
        foreach (var component in entity.Components)
        {
            types.Add(component.GetType().Name);
            if (types.Count == 8) break;
        }
        return string.Join(",", types);
    }
}
