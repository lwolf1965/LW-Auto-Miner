using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;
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
        DEntityContext data = miner.Entity.Data;
        if (!data.Has<BoundingBoxData>()) throw new InvalidOperationException("miner has no bounding box");
        BoundingBox bounds = data.Get<BoundingBoxData>().BoundingBox;
        Vector3 half = bounds.Size * 0.5f;
        WorldTransform pose = ShipAccess.GridTransform(miner);
        RockRay rays = new(session, miner);
        (Vector3 a, Vector3 b) = ShipAxes.SideAxes(nose);

        return new[] { a, -a, b, -b }.Select(side =>
        {
            Vector3 across = Vector3.Dot(side, a) != 0 ? b : a;
            float reach = Math.Abs(Vector3.Dot(half, side));
            SideRoom room = new(side, NameOf(side), null, null);
            for (int along = -1; along <= 1; along++)
            for (int wide = -1; wide <= 1; wide++)
            {
                Vector3 start = bounds.Center + nose * (Math.Abs(Vector3.Dot(half, nose)) * along * Spread) +
                    across * (Math.Abs(Vector3.Dot(half, across)) * wide * Spread);
                Vector3 end = start + side.Times(reach + MiningScenario.ClearanceRange);
                if (rays.Cast(pose.ToWorld(start), pose.ToWorld(end)).Rock is not { } hit) continue;
                double metres = hit - reach;
                if (room.Metres is { } known && metres >= known) continue;
                room = room with { Metres = metres, Where = along > 0 ? "front" : along < 0 ? "rear" : "middle" };
            }
            return room;
        }).ToArray();
    }

    private static string NameOf(Vector3 axis) => ShipAxes.All.First(x => x.Axis == axis).Name;
}
