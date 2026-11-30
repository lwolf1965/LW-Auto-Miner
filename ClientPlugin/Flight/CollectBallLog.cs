using Keen.VRage.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// Temporary, log only: why the straight start of collecting finds material at 0 m. For each collect cut: where the
/// solid cells inside its ball are, the nearest solid cell ahead of the ball, and what the game's drill detects.
/// Read at the level of detail the flight uses and at full detail. Places are in metres from the ball centre:
/// along the drill line, then the ship's own right (x) and up (y).
/// </summary>
internal static class CollectBallLog
{
    private const double Range = 12;

    public static IEnumerable<string> Describe(GridInfo miner, IEnumerable<VoxelStorageComponentBase> bodies,
        Vector3D along, Vector3D shipRight, Vector3D shipUp)
    {
        List<VoxelStorageComponentBase> open = bodies.Where(VoxelAccess.IsOpen).ToList();
        int index = 0;
        foreach (DrillCut cut in DrillAccess.Cuts(miner, collect: true))
        {
            index++;
            (BlockInfo block, DrillComponent drill, _, WorldTransform transform) = cut;
            string name = $"BALL drill{index} '{block.Name}'";
            string detected = string.Join(", ", DrillAccess.Detected(drill)
                .Select(p => $"{OreNames.Short(p.Key?.ToString()) ?? "?"}={p.Value}"));
            Vector3D offset = transform.Position - ShipAccess.BoxCentre(miner.Grid);
            yield return FormattableString.Invariant(
                $"{name} action={drill.CurrentAction} cut={DrillAccess.Size(cut.Shape)} centreFromShip along={Vector3D.Dot(offset, along):0.00} x={Vector3D.Dot(offset, shipRight):0.00} y={Vector3D.Dot(offset, shipUp):0.00} gameDetects: {(detected.Length == 0 ? "nothing" : detected)}");
            if (cut.Radius is not { } radius) continue;
            int body = 0;
            foreach (VoxelStorageComponentBase storage in open)
            {
                body++;
                int used = VoxelMap.LodFor(storage.VoxelSize);
                foreach (int lod in used == 0 ? new[] { 0 } : new[] { used, 0 })
                {
                    string found = Count(storage, lod, transform.Position, radius, along, shipRight, shipUp);
                    if (found != null) yield return $"{name} body{body} {found}";
                }
            }
        }
    }

    /// <summary>Null: no data here, or nothing solid inside the ball or ahead of it.</summary>
    private static string Count(VoxelStorageComponentBase storage, int lod, Vector3D centre, double radius,
        Vector3D along, Vector3D shipRight, Vector3D shipUp)
    {
        VoxelView view = new(storage, lod);
        float cell = view.CellMetres;
        Vector3D a = view.ToCells(centre);
        // One metre along each axis, in the storage's axes.
        Vector3D Axis(Vector3D world) => (view.ToCells(centre + world) - a) * cell;
        VoxelBlock data = view.Read(CellBox.Around(a, view.ToCells(centre + along * Range), radius / cell));
        if (data == null) return null;

        Ball ball = new(radius, Axis(along), Axis(shipRight), Axis(shipUp));
        foreach ((int code, Vector3D place) in data.Solid()) ball.Add(code, (place - a) * cell);
        return ball.Describe(lod, cell);
    }

    /// <summary>The solid cells inside one ball and the nearest one ahead of it.</summary>
    private sealed class Ball(double radius, Vector3D ahead, Vector3D right, Vector3D up)
    {
        private readonly Spread inside = new();
        private readonly int[] depths = new int[3]; // how far inside the edge: more than 1 m, 0.5 to 1 m, the outer 0.5 m
        private readonly SortedDictionary<int, int> materials = new();
        private double nearestInside = double.MaxValue;
        private double? nextTouch;
        private string nextPlace = "";

        /// <summary>The point is in metres from the ball centre, in the storage's axes.</summary>
        public void Add(int code, Vector3D point)
        {
            (double f, double r, double u) = Along(point);
            double distance = point.Length();
            if (distance <= radius)
            {
                inside.Add(f, r, u);
                nearestInside = Math.Min(nearestInside, distance);
                depths[distance < radius - 1 ? 0 : distance < radius - 0.5 ? 1 : 2]++;
                materials[code] = materials.GetValueOrDefault(code) + 1;
            }
            else if (ReachRules.Touch(point, ahead, radius) is { } touch && touch > 0 && touch <= Range &&
                     (nextTouch == null || touch < nextTouch))
            {
                nextTouch = touch;
                nextPlace = FormattableString.Invariant($"along={f:0.00} x={r:0.00} y={u:0.00}");
            }
        }

        private (double Along, double X, double Y) Along(Vector3D point) =>
            (Vector3D.Dot(point, ahead), Vector3D.Dot(point, right), Vector3D.Dot(point, up));

        public string Describe(int lod, float cell)
        {
            if (inside.Count == 0 && nextTouch == null) return null;

            string next = nextTouch is { } t
                ? FormattableString.Invariant($"nextAhead touch={t:0.00} at {nextPlace}")
                : "nextAhead none";
            string head = FormattableString.Invariant($"lod={lod} cell={cell:0.###} inside={inside.Count}");
            if (inside.Count == 0) return $"{head} {next}";
            string names = string.Join(",", materials.Select(m => $"{VoxelAccess.MaterialOfCode(m.Key)}={m.Value}"));
            return FormattableString.Invariant(
                $"{head} {inside.Describe()} nearestToCentre={nearestInside:0.00} deeperThan1m={depths[0]} 0.5to1m={depths[1]} outer0.5m={depths[2]} materials {names} {next}");
        }
    }

    private sealed class Spread
    {
        private readonly double[] low = { double.MaxValue, double.MaxValue, double.MaxValue };
        private readonly double[] high = { double.MinValue, double.MinValue, double.MinValue };
        private readonly double[] sum = new double[3];
        private int ahead;

        public int Count { get; private set; }

        public void Add(double along, double x, double y)
        {
            Count++;
            if (along > 0) ahead++;
            double[] values = [along, x, y];
            for (int i = 0; i < 3; i++)
            {
                low[i] = Math.Min(low[i], values[i]);
                high[i] = Math.Max(high[i], values[i]);
                sum[i] += values[i];
            }
        }

        public string Describe() => FormattableString.Invariant(
            $"(ahead={ahead} behind={Count - ahead}) along {low[0]:0.00}..{high[0]:0.00} avg {sum[0] / Count:0.00}, x {low[1]:0.00}..{high[1]:0.00} avg {sum[1] / Count:0.00}, y {low[2]:0.00}..{high[2]:0.00} avg {sum[2] / Count:0.00}");
    }
}
