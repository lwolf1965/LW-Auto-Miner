using Keen.VRage.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Record;

/// <summary>
/// Snapshots of the asteroid data around the ship, in their own file, to rebuild cave and ore without the game. One
/// asteroid can be several voxel bodies; each round takes one snapshot per body in reach, a few layers per sample.
/// </summary>
internal sealed class VoxelMap : IDisposable
{
    private const double SnapshotSeconds = 5;
    private const double HalfSizeMetres = 32;
    private const double CellMetres = 1;
    private const int LayersPerStep = 8;

    private sealed class Snapshot
    {
        public VoxelStorageComponentBase Storage;
        public string Header;
        public int Number, Lod, NextZ;
        public Vector3I Min, Max;
        public readonly SortedSet<int> Materials = new();
    }

    private readonly string path;
    private StreamWriter writer;
    private readonly Queue<Snapshot> pending = new();
    /// <summary>A fixed number for each body, to tell them apart in the file.</summary>
    private readonly Dictionary<VoxelStorageComponentBase, int> bodies = new();
    private double nextStart;
    private int count, round;
    private readonly HashSet<int> namedMaterials = new();

    public VoxelMap(string path) => this.path = path;

    /// <summary>The level of detail whose cells are closest to <see cref="CellMetres"/>.</summary>
    public static int LodFor(float voxelSize) => Math.Max(0, (int)Math.Round(Math.Log2(CellMetres / voxelSize)));

    public void Step(double time, GridInfo miner, IEnumerable<VoxelStorageComponentBase> storages)
    {
        if (pending.Count == 0)
        {
            if (time < nextStart) return;
            StartRound(time, miner, storages);
            if (pending.Count == 0) return;
            nextStart = time + SnapshotSeconds;
        }

        Snapshot snapshot = pending.Peek();
        if (snapshot.Header != null)
        {
            writer.WriteLine(snapshot.Header);
            snapshot.Header = null;
        }
        if (!VoxelAccess.IsOpen(snapshot.Storage))
        {
            writer.WriteLine($"END {snapshot.Number} cut short: the asteroid data was closed");
            pending.Dequeue();
            return;
        }
        WriteSlab(time, snapshot);
        if (snapshot.NextZ <= snapshot.Max.Z) return;
        writer.WriteLine($"END {snapshot.Number}");
        writer.Flush();
        pending.Dequeue();
    }

    /// <summary>The next few layers of a snapshot, and the names of materials seen for the first time.</summary>
    private void WriteSlab(double time, Snapshot snapshot)
    {
        int lastZ = Math.Min(snapshot.NextZ + LayersPerStep - 1, snapshot.Max.Z);
        VoxelBlock block = VoxelAccess.Read(snapshot.Storage, snapshot.Lod,
            new Vector3I(snapshot.Min.X, snapshot.Min.Y, snapshot.NextZ), new Vector3I(snapshot.Max.X, snapshot.Max.Y, lastZ));
        snapshot.NextZ = lastZ + 1;
        if (block == null) return;

        foreach (int code in block.Codes)
        {
            if (code != 0) snapshot.Materials.Add(code - 1);
        }
        foreach (int index in snapshot.Materials)
        {
            if (namedMaterials.Add(index)) writer.WriteLine($"MAT {index} {VoxelAccess.MaterialName((byte)index)}");
        }
        writer.WriteLine(FormattableString.Invariant(
            $"SLAB {snapshot.Number} t={time:0.00} min=({block.Min.X},{block.Min.Y},{block.Min.Z}) size=({block.Size.X},{block.Size.Y},{block.Size.Z}) ") +
            RunLength.Encode(block.Codes));
    }

    private void StartRound(double time, GridInfo miner, IEnumerable<VoxelStorageComponentBase> storages)
    {
        Vector3D centre = ShipAccess.BoxCentre(miner.Grid);
        WorldTransform ship = ShipAccess.GridTransform(miner.Grid);
        bool started = false;
        foreach (VoxelStorageComponentBase storage in storages.ToList())
        {
            if (!VoxelAccess.IsOpen(storage)) continue;
            int lod = LodFor(storage.VoxelSize);
            VoxelView view = new(storage, lod);
            float cell = view.CellMetres;
            int half = (int)Math.Ceiling(HalfSizeMetres / cell);
            Vector3I middle = CellBox.Floor(view.ToCells(centre));
            Vector3I min = new(middle.X - half, middle.Y - half, middle.Z - half);
            Vector3I max = new(min.X + 2 * half - 1, min.Y + 2 * half - 1, min.Z + 2 * half - 1);
            Vector3I size = storage.Storage.Size;
            if (max.X < 0 || max.Y < 0 || max.Z < 0 || min.X >= size.X >> lod || min.Y >= size.Y >> lod || min.Z >= size.Z >> lod)
                continue;

            Open();
            if (!started)
            {
                started = true;
                round++;
            }
            if (!bodies.TryGetValue(storage, out int body)) bodies.Add(storage, body = bodies.Count + 1);
            WorldTransform transform = storage.ComputeCenteredTransform();
            string header = FormattableString.Invariant(
                $"SNAP {++count} t={time:0.00} round={round} body={body} voxelSize={storage.VoxelSize} lod={lod} cellMetres={cell} storageSize=({size.X},{size.Y},{size.Z}) ") +
                $"storagePos={Format.World(transform.Position)} storageRot={Format.Rotation(transform.Orientation)} " +
                $"shipCentre={Format.World(centre)} shipRot={Format.Rotation(ship.Orientation)}";
            pending.Enqueue(new Snapshot { Storage = storage, Header = header, Number = count, Lod = lod, Min = min, Max = max, NextZ = min.Z });
        }
    }

    private void Open()
    {
        if (writer != null) return;
        writer = new StreamWriter(path, append: false, Encoding.UTF8);
        writer.WriteLine("Asteroid snapshots. Cell (i,j,k) at lod has its sample point at storagePos + storageRot * " +
                         "((i,j,k) * cellMetres). SLAB: run-length 'count:code', x fastest then y then z; " +
                         "code 0 = empty, otherwise material number + 1 (names in MAT lines).");
    }

    public void Dispose() => writer?.Dispose();
}
