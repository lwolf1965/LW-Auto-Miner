using Keen.VRage.Physics.Queries;
using Keen.VRage.Physics;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.DCS.Accessors;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClientPlugin.Probe;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Log only: many thin rays that count only rock, when the miner is stuck or blocked and on the fast way back. They
/// start inside the ship box. A value is the distance from the box face; below zero is rock inside the box.
/// </summary>
internal static class StuckScan
{
    private const float StartShare = 0.9f; // rays along the nose start this far towards the front

    public static void Log(FlightContext context, string why) => Guard(context, () =>
    {
        Stopwatch watch = Stopwatch.StartNew();
        Box box = new(context);
        (Vector3 a, Vector3 b) = ShipAxes.SideAxes(box.Nose);
        FlightLog.Sample($"{context.Tag} SCAN start ({why}): depth={context.Drill?.Depth:0.000}, " +
                         $"{context.Drill?.DescribeDrift()}; metres from the box face, below zero = inside the box");

        IReadOnlyList<float> across = ScanRules.Places(ScanRules.CountFor(2 * box.Extent(a), MiningScenario.ScanBackSpacing));
        IReadOnlyList<float> high = ScanRules.Places(ScanRules.CountFor(2 * box.Extent(b), MiningScenario.ScanBackSpacing));
        int rays = 0;
        foreach (float v in high.Reverse())
        {
            double?[] row = across.Select(u => box.Back(a * (box.Extent(a) * u) + b * (box.Extent(b) * v))).ToArray();
            rays += row.Length;
            FlightLog.Sample($"{context.Tag} SCAN back, {NameOf(b)} {box.Extent(b) * v,5:0.00}, " +
                             $"from {NameOf(-a)} to {NameOf(a)}:{ScanRules.Row(row)}");
        }

        foreach (Vector3 side in new[] { a, -a, b, -b })
        {
            Vector3 wide = Vector3.Dot(side, a) != 0 ? b : a;
            foreach (float w in ScanRules.Places(MiningScenario.ScanSideAcross))
            {
                double?[] row = ScanRules.Places(MiningScenario.ScanSideAlong)
                    .Select(along => box.Side(side, box.Nose * (box.Extent(box.Nose) * along) + wide * (box.Extent(wide) * w)))
                    .ToArray();
                rays += row.Length;
                FlightLog.Sample($"{context.Tag} SCAN side {NameOf(side)}, {NameOf(wide)} {box.Extent(wide) * w,5:0.00}, " +
                                 $"from rear to front:{ScanRules.Row(row)}");
            }
        }
        FlightLog.Info($"{context.Tag} SCAN end ({why}): {rays} rays in {watch.Elapsed.TotalMilliseconds:0.0} ms");
    });

    public static void LogFlightRays(FlightContext context) => Guard(context, () =>
    {
        Box box = new(context);
        (Vector3 a, Vector3 b) = ShipAxes.SideAxes(box.Nose);
        (float U, float V)[] places = new (float U, float V)[] { (0, 0), (-1, 1), (1, 1), (-1, -1), (1, -1) };
        double?[] row = places.Select(p => box.Back(a * (box.Extent(a) * p.U) + b * (box.Extent(b) * p.V),
            FlightRayRange)).ToArray();
        FlightLog.Sample($"{context.Tag} BACKRAYS depth={context.Drill.Depth:0.000} " +
                         $"speed={ShipAccess.Velocity(context.Grid).Length():0.00}, middle and corners:{ScanRules.Row(row)}");
    });

    /// <summary>
    /// Log only, for a ship that does not move although the rock rays show room: every hit of rays from the box centre
    /// to the 6 faces and the 8 corners, rock or not, with what was hit. Shows a hit that the rock rays skip.
    /// </summary>
    public static void LogAllHits(FlightContext context, string why) => Guard(context, () =>
    {
        Box box = new(context);
        FlightLog.Info($"{context.Tag} WEDGE ({why}): rays from the box centre to the faces and corners, all hits, " +
                       $"metres from the box surface (below zero = inside the box); speed={ShipAccess.Velocity(context.Grid).Length():0.000}");
        (Vector3 a, Vector3 b) = ShipAxes.SideAxes(box.Nose);
        List<(string Name, Vector3 Direction)> directions = new()
        {
            ("front", box.Nose), ("rear", -box.Nose), ("left", -a), ("right", a), ("down", -b), ("up", b)
        };
        foreach (float n in new[] { -1f, 1f })
            foreach (float x in new[] { -1f, 1f })
                foreach (float y in new[] { -1f, 1f })
                    directions.Add(($"{(n > 0 ? "front" : "rear")} {(x > 0 ? "right" : "left")} {(y > 0 ? "up" : "down")} corner",
                        Vector3.Normalize(box.Nose * n * box.Extent(box.Nose) + a * x * box.Extent(a) + b * y * box.Extent(b))));
        foreach ((string name, Vector3 direction) in directions)
            FlightLog.Info($"{context.Tag} WEDGE {name,-24} {box.AllHits(direction)}");
    });

    private const double FlightRayRange = 60; // m, more than the braking distance from the fast speed

    private static void Guard(FlightContext context, Action look)
    {
        try
        {
            look();
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{context.Tag} SCAN failed: {e}");
        }
    }

    private static string NameOf(Vector3 axis) => ShipAxes.All.First(x => x.Axis == axis).Name;

    private sealed class Box
    {
        private readonly RockRay rays;
        private readonly Session session;
        private readonly CubeGridComponent grid;
        private readonly IPhysics physics;
        private readonly Vector3 sideA, sideB;
        private readonly Pose pose;
        private readonly Vector3 centre, half;

        public Box(FlightContext context)
        {
            DEntityContext data = context.Grid.Entity.Data;
            if (!data.Has<BoundingBoxData>()) throw new InvalidOperationException("miner has no bounding box");
            BoundingBox bounds = data.Get<BoundingBoxData>().BoundingBox;
            (centre, half) = (bounds.Center, bounds.Size * 0.5f);
            pose = FlightContext.GridPoseOf(context.Grid);
            rays = new RockRay(context.Session, context.Grid);
            Nose = context.Plan.Nose;
            (session, grid) = (context.Session, context.Grid);
            physics = context.Session.SessionComponents.Single<IPhysics>();
            (sideA, sideB) = ShipAxes.SideAxes(Nose);
        }

        public Vector3 Nose { get; }

        public float Extent(Vector3 axis) => Math.Abs(Vector3.Dot(half, axis));

        public double? Back(Vector3 offset, double range = MiningScenario.ClearanceRange)
        {
            float length = Extent(Nose);
            Vector3 start = centre + offset + Nose * (length * StartShare);
            return Cast(start, -Nose, length * (1 + StartShare), range);
        }

        public string AllHits(Vector3 direction)
        {
            // The distance from the centre to the box surface along the direction.
            float inside = Math.Min(Extent(Nose) / Math.Max(0.001f, Math.Abs(Vector3.Dot(direction, Nose))),
                Math.Min(Extent(sideA) / Math.Max(0.001f, Math.Abs(Vector3.Dot(direction, sideA))),
                    Extent(sideB) / Math.Max(0.001f, Math.Abs(Vector3.Dot(direction, sideB)))));
            Vector3 end = centre + direction * (inside + 1.5f);
            using RayHits cast = RayHits.Ray(physics, grid.Entity, pose.ToWorld(centre), WorldMath.Offset(pose.ToWorld(centre), pose.ToWorld(end)));
            string text = "";
            foreach (SweepQueryHit hit in cast.All)
            {
                if (hit.Fraction < 0) continue;
                Entity entity = RayHits.EntityOf(session, hit.Body);
                string kind = entity == null ? "no entity" : RockRay.IsRock(entity) ? "rock" : entity.ToString();
                text += $" [{kind} at {hit.Fraction * (inside + 1.5f) - inside:0.00}]";
            }
            return text == "" ? "no hits" : text.TrimStart();
        }

        public double? Side(Vector3 side, Vector3 offset) => Cast(centre + offset, side, Extent(side), MiningScenario.ClearanceRange);

        private double? Cast(Vector3 start, Vector3 direction, double toFace, double range)
        {
            Vector3 end = start + direction * (float)(toFace + range);
            return rays.Cast(pose.ToWorld(start), pose.ToWorld(end)).Rock - toFace;
        }
    }
}
