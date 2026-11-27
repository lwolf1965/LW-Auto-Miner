using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// How far ahead rock is in the space the ship would fly through. Asteroid data and thin rays: either one is enough to
/// say there is rock. <c>Known</c> false: no data could be read, so nothing counts as open.
/// </summary>
internal sealed class RockInPath
{
    internal readonly record struct Result(bool Known, double? Data, double? Rays)
    {
        public double? Nearest => GapRules.Nearer(Data, Rays);
        public bool Open => Known && Nearest == null;
        public string Describe() => !Known ? "no asteroid data" :
            $"data {Data?.ToString("0.0") ?? "clear"}, rays {Rays?.ToString("0.0") ?? "clear"}";
    }

    private const double SegmentMetres = 8; // the data is read piece by piece, so a long slanted path stays cheap

    private readonly CubeGridComponent miner;
    private readonly IEnumerable<VoxelStorageComponentBase> bodies;
    private readonly ObstacleCheck rays;

    public RockInPath(CubeGridComponent miner, IEnumerable<VoxelStorageComponentBase> bodies, ObstacleCheck rays)
    {
        this.miner = miner;
        this.bodies = bodies;
        this.rays = rays;
    }

    /// <summary>
    /// Looks <paramref name="range"/> metres ahead of the front of the ship box, along <paramref name="direction"/>.
    /// <paramref name="orientation"/> says how wide and high the path is: the rotation the ship flies it in.
    /// </summary>
    public Result Look(Vector3 nose, Vector3 direction, Quaternion orientation, double range)
    {
        var (known, data) = InData(nose, direction, orientation, range);
        return new Result(known, data, rays.Find(nose, direction, range).Rock);
    }

    public (bool Known, double? Distance) InData(Vector3 nose, Vector3 direction, Quaternion orientation, double range)
    {
        var open = bodies.Where(VoxelAccess.IsOpen).ToList();
        var data = miner.Entity.Data;
        if (open.Count == 0 || !data.Has<BoundingBoxData>()) return (false, null);

        var half = data.Get<BoundingBoxData>().BoundingBox.Size * 0.5f;
        var (axisA, axisB) = ShipAxes.SideAxes(nose);
        var shape = new PathShape(
            Front: Math.Abs(Vector3.Dot(half, nose)),
            HalfA: Math.Abs(Vector3.Dot(half, axisA)),
            HalfB: Math.Abs(Vector3.Dot(half, axisB)));
        var centre = ShipAccess.BoxCentre(miner);
        var along = (Vector3D)direction;
        var sideA = (Vector3D)Vector3.Transform(axisA, orientation);
        var sideB = (Vector3D)Vector3.Transform(axisB, orientation);

        for (var from = 0.0; from < range; from += SegmentMetres)
        {
            var length = Math.Min(SegmentMetres, range - from);
            double? nearest = null;
            foreach (var body in open)
                nearest = GapRules.Nearer(nearest, InSegment(body, centre, along, sideA, sideB, shape, from, length));
            if (nearest != null) return (true, nearest);
        }
        return (true, null);
    }

    private readonly record struct PathShape(double Front, double HalfA, double HalfB);

    private static double? InSegment(VoxelStorageComponentBase body, Vector3D centre, Vector3D along, Vector3D sideA,
        Vector3D sideB, in PathShape shape, double from, double length)
    {
        var lod = VoxelMap.LodFor(body.VoxelSize);
        var scale = 1 << lod;
        var cell = body.VoxelSize * scale;
        var origin = VoxelAccess.ToCells(body, centre) / scale;
        var alongCells = VoxelAccess.ToCells(body, centre + along) / scale - origin;
        var aCells = VoxelAccess.ToCells(body, centre + sideA) / scale - origin;
        var bCells = VoxelAccess.ToCells(body, centre + sideB) / scale - origin;

        // The box of cells around this piece of the path.
        var low = new Vector3D(double.MaxValue, double.MaxValue, double.MaxValue);
        var high = new Vector3D(double.MinValue, double.MinValue, double.MinValue);
        for (var i = 0; i < 8; i++)
        {
            var corner = centre +
                         along * (shape.Front + from + ((i & 1) == 0 ? 0 : length)) +
                         sideA * (((i & 2) == 0 ? -1 : 1) * (shape.HalfA + MiningScenario.GapSideMargin)) +
                         sideB * (((i & 4) == 0 ? -1 : 1) * (shape.HalfB + MiningScenario.GapSideMargin));
            var point = VoxelAccess.ToCells(body, corner) / scale;
            low = new Vector3D(Math.Min(low.X, point.X), Math.Min(low.Y, point.Y), Math.Min(low.Z, point.Z));
            high = new Vector3D(Math.Max(high.X, point.X), Math.Max(high.Y, point.Y), Math.Max(high.Z, point.Z));
        }
        var block = VoxelAccess.Read(body, lod,
            new Vector3I((int)Math.Floor(low.X), (int)Math.Floor(low.Y), (int)Math.Floor(low.Z)),
            new Vector3I((int)Math.Ceiling(high.X), (int)Math.Ceiling(high.Y), (int)Math.Ceiling(high.Z)));
        if (block == null) return null;

        double? nearest = null;
        var index = 0;
        for (var z = 0; z < block.Size.Z; z++)
        for (var y = 0; y < block.Size.Y; y++)
        for (var x = 0; x < block.Size.X; x++)
        {
            if (block.Codes[index++] == 0) continue;
            var offset = new Vector3D(block.Min.X + x, block.Min.Y + y, block.Min.Z + z) - origin;
            // The cell vectors are one metre long in cells, so this turns the offset back into metres.
            var metres = Vector3D.Dot(offset, alongCells) * cell * cell;
            if (!GapRules.InPath(metres, Vector3D.Dot(offset, aCells) * cell * cell,
                    Vector3D.Dot(offset, bCells) * cell * cell, shape.Front + from, length,
                    shape.HalfA, shape.HalfB, MiningScenario.GapSideMargin)) continue;
            nearest = GapRules.Nearer(nearest, metres - shape.Front);
        }
        return nearest;
    }
}
