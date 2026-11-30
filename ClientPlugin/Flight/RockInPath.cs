using Keen.VRage.DCS.Accessors;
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
        (bool known, double? data) = InData(nose, direction, orientation, range);
        return new Result(known, data, rays.Find(nose, direction, range).Rock);
    }

    public (bool Known, double? Distance) InData(Vector3 nose, Vector3 direction, Quaternion orientation, double range)
    {
        List<VoxelStorageComponentBase> open = bodies.Where(VoxelAccess.IsOpen).ToList();
        DEntityContext data = miner.Entity.Data;
        if (open.Count == 0 || !data.Has<BoundingBoxData>()) return (false, null);

        Vector3 half = data.Get<BoundingBoxData>().BoundingBox.Size * 0.5f;
        (Vector3 axisA, Vector3 axisB) = ShipAxes.SideAxes(nose);
        PathShape shape = new(
            Front: Math.Abs(Vector3.Dot(half, nose)),
            HalfA: Math.Abs(Vector3.Dot(half, axisA)),
            HalfB: Math.Abs(Vector3.Dot(half, axisB)));
        Vector3D centre = ShipAccess.BoxCentre(miner);
        PathFrame frame = new(centre, direction, Vector3.Transform(axisA, orientation),
            Vector3.Transform(axisB, orientation));

        for (double from = 0.0; from < range; from += SegmentMetres)
        {
            double length = Math.Min(SegmentMetres, range - from);
            double? nearest = null;
            foreach (VoxelStorageComponentBase body in open)
                nearest = GapRules.Nearer(nearest, InSegment(body, frame, shape, from, length));
            if (nearest != null) return (true, nearest);
        }
        return (true, null);
    }

    private readonly record struct PathShape(double Front, double HalfA, double HalfB);

    /// <summary>The path in the world: where it starts from, its direction and its two side axes.</summary>
    private readonly record struct PathFrame(Vector3D Centre, Vector3D Along, Vector3D SideA, Vector3D SideB);

    private static double? InSegment(VoxelStorageComponentBase body, in PathFrame path, in PathShape shape, double from,
        double length)
    {
        VoxelView view = new(body);
        VoxelBlock block = view.Read(Around(view, path, shape, from, length));
        if (block == null) return null;

        float cell = view.CellMetres;
        Vector3D origin = view.ToCells(path.Centre);
        Vector3D alongCells = view.ToCells(path.Centre + path.Along) - origin;
        Vector3D aCells = view.ToCells(path.Centre + path.SideA) - origin;
        Vector3D bCells = view.ToCells(path.Centre + path.SideB) - origin;

        double? nearest = null;
        foreach ((_, Vector3D place) in block.Solid())
        {
            Vector3D offset = place - origin;
            // The cell vectors are one metre long in cells, so this turns the offset back into metres.
            double metres = Vector3D.Dot(offset, alongCells) * cell * cell;
            if (!GapRules.InPath(metres, Vector3D.Dot(offset, aCells) * cell * cell,
                    Vector3D.Dot(offset, bCells) * cell * cell, shape.Front + from, length,
                    shape.HalfA, shape.HalfB, MiningScenario.GapSideMargin)) continue;
            nearest = GapRules.Nearer(nearest, metres - shape.Front);
        }
        return nearest;
    }

    /// <summary>The box of cells around one piece of the path.</summary>
    private static CellBox Around(VoxelView view, in PathFrame path, in PathShape shape, double from, double length)
    {
        Span<Vector3D> corners = stackalloc Vector3D[8];
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3D corner = path.Centre +
                              path.Along * (shape.Front + from + ((i & 1) == 0 ? 0 : length)) +
                              path.SideA * (((i & 2) == 0 ? -1 : 1) * (shape.HalfA + MiningScenario.GapSideMargin)) +
                              path.SideB * (((i & 4) == 0 ? -1 : 1) * (shape.HalfB + MiningScenario.GapSideMargin));
            corners[i] = view.ToCells(corner);
        }
        return CellBox.Covering(corners);
    }
}
