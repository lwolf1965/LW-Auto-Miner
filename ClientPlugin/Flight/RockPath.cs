using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// What the asteroid data has in the way of one straight move of the whole ship box. <c>Cells</c>: solid data cells the
/// box would run into, <c>OreCells</c> of them ore. <c>First</c>: metres of the move before the first one.
/// <c>InsideAtStart</c>: solid cells inside the box before the move (its empty corners); they do not count.
/// </summary>
internal readonly record struct RockPathReport(bool Known, int Cells, int OreCells, double? First, int InsideAtStart,
    long CellsRead, double Milliseconds)
{
    public bool Clear => Known && Cells == 0;

    public string Describe() => !Known
        ? "no asteroid data"
        : (Cells == 0 ? "clear" : $"{Cells} solid cells ({OreCells} ore), the first after {First:0.0} m") +
          $", {InsideAtStart} inside the box at the start; {CellsRead} read in {Milliseconds:0.0} ms";
}

/// <summary>
/// The check before a sideways move: the asteroid data in the space the ship box passes through. Rays can miss rock
/// between them. Reads only bodies already found. Read only.
/// </summary>
internal static class RockPath
{
    private sealed class Counts
    {
        public int Cells, OreCells, Inside;
        public double? First;
        public long Read;
    }

    /// <param name="way">The move, in world axes; the ship keeps the rotation it has now.</param>
    /// <param name="from">The middle of the ship box at the start of the move; the box where it is now when null.</param>
    public static RockPathReport Check(FlightContext context, IEnumerable<VoxelStorageComponentBase> found, Vector3 way,
        Vector3D? from = null)
    {
        Stopwatch watch = Stopwatch.StartNew();
        List<VoxelStorageComponentBase> bodies = found.Where(VoxelAccess.IsOpen).ToList();
        if (bodies.Count == 0 || !ShipAccess.TryBoxSize(context.Grid, out Vector3 size))
            return new RockPathReport(false, 0, 0, null, 0, 0, watch.Elapsed.TotalMilliseconds);

        Pose pose = FlightContext.GridPoseOf(context.Grid);
        Vector3D boxCentre = from ?? ShipAccess.BoxCentre(context.Grid);
        Quaternion toShip = Quaternion.Inverse(pose.Orientation);
        double margin = MiningScenario.PathMargin;
        SweptBox swept = new((Vector3D)(size * 0.5f) + new Vector3D(margin, margin, margin),
            (Vector3D)Vector3.Transform(way, toShip));

        Counts counts = new();
        foreach (VoxelStorageComponentBase body in bodies) Read(body, boxCentre, way, size, toShip, swept, counts);
        return new RockPathReport(true, counts.Cells, counts.OreCells, counts.First * way.Length(), counts.Inside,
            counts.Read, watch.Elapsed.TotalMilliseconds);
    }

    private static void Read(VoxelStorageComponentBase body, Vector3D boxCentre, Vector3 way, Vector3 size,
        Quaternion toShip, SweptBox swept, Counts counts)
    {
        VoxelView view = new(body);
        // A ball around the box covers it however the data is turned.
        double reach = (size.Length() * 0.5 + MiningScenario.PathMargin * 2) / view.CellMetres;
        CellBox box = CellBox.Around(view.ToCells(boxCentre), view.ToCells(boxCentre + (Vector3D)way), reach);
        VoxelBlock data = view.Read(box);
        if (data == null) return;
        counts.Read += box.Count;

        VoxelPlaces places = view.Places();
        foreach ((int code, Vector3D cell) in data.Solid())
        {
            Vector3D local = Vector3D.Transform(places.ToWorld(cell) - boxCentre, toShip);
            if (swept.FirstReach(local) is not { } share) continue;
            if (share <= 0)
            {
                counts.Inside++;
                continue;
            }
            counts.Cells++;
            if (OreNames.IsOre(VoxelAccess.MaterialOfCode(code))) counts.OreCells++;
            if (counts.First is not { } first || share < first) counts.First = share;
        }
    }
}
