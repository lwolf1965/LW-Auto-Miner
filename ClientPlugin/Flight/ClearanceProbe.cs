using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The room on the four sides of a ship, from thin rays that count only rock: 3 x 3 per side, starting inside the ship,
/// so that none begins in rock when the ship touches it. Something thin can pass between them. Read only.
/// </summary>
internal static class ClearanceProbe
{
    private const float Spread = 0.9f; // share of the half size the outer rays start at

    public static IReadOnlyList<SideRoom> Look(Session session, CubeGridComponent miner, Vector3 nose)
    {
        var data = miner.Entity.Data;
        if (!data.Has<BoundingBoxData>()) throw new InvalidOperationException("miner has no bounding box");
        var bounds = data.Get<BoundingBoxData>().BoundingBox;
        var half = bounds.Size * 0.5f;
        var pose = ShipAccess.Transform(miner);
        var rays = new RockRay(session, miner);
        var (a, b) = ShipAxes.SideAxes(nose);

        Vector3D World(Vector3 local) => pose.Position + (Vector3D)Vector3.Transform(local, pose.Orientation);

        return new[] { a, -a, b, -b }.Select(side =>
        {
            var across = Vector3.Dot(side, a) != 0 ? b : a;
            var reach = Math.Abs(Vector3.Dot(half, side));
            var room = new SideRoom(side, NameOf(side), null, null);
            for (var along = -1; along <= 1; along++)
            for (var wide = -1; wide <= 1; wide++)
            {
                var start = bounds.Center + nose * (Math.Abs(Vector3.Dot(half, nose)) * along * Spread) +
                            across * (Math.Abs(Vector3.Dot(half, across)) * wide * Spread);
                var end = start + side * (reach + (float)MiningScenario.ClearanceRange);
                if (rays.Cast(World(start), World(end)).Rock is not { } hit) continue;
                var metres = hit - reach;
                if (room.Metres is { } known && metres >= known) continue;
                room = room with { Metres = metres, Where = along > 0 ? "front" : along < 0 ? "rear" : "middle" };
            }
            return room;
        }).ToArray();
    }

    private static string NameOf(Vector3 axis) => ShipAxes.All.First(x => x.Axis == axis).Name;
}
