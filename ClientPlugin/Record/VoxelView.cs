using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Record;

/// <summary>Where the data cells of one body are in the world.</summary>
internal readonly record struct VoxelPlaces(WorldTransform Body, double CellMetres)
{
    public Vector3D ToWorld(Vector3D cell) => Body.Position + Vector3D.Transform(cell * CellMetres, Body.Orientation);
}

/// <summary>The data of one asteroid body at one level of detail. Places are in cells of that level.</summary>
internal readonly struct VoxelView
{
    private readonly VoxelStorageComponentBase body;

    /// <summary>At the level of detail the flight uses.</summary>
    public VoxelView(VoxelStorageComponentBase body) : this(body, VoxelMap.LodFor(body.VoxelSize))
    {
    }

    public VoxelView(VoxelStorageComponentBase body, int lod)
    {
        this.body = body;
        Lod = lod;
    }

    public int Lod { get; }

    private int Scale => 1 << Lod;

    public float CellMetres => body.VoxelSize * Scale;

    /// <summary>The same size, multiplied in double: for places that must be exact far from the body's centre.</summary>
    public double CellMetresExact => Scale * (double)body.VoxelSize;

    public Vector3D ToCells(Vector3D world) => VoxelAccess.ToCells(body, world) / Scale;

    /// <summary>The way back from cells to the world, for many cells in a row.</summary>
    public VoxelPlaces Places() => new(body.ComputeCenteredTransform(), CellMetresExact);

    /// <summary>The cells of the box that lie inside the body's data. Null if none do.</summary>
    public VoxelBlock Read(CellBox box) => VoxelAccess.Read(body, Lod, box.Min, box.Max);
}
