using ClientPlugin.Probe;
using System;
using System.Collections.Generic;
using ClientPlugin.Flight;
using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Voxels.Components;
using Keen.VRage.Voxels.Definitions;
using Keen.VRage.Voxels.Storage;

namespace ClientPlugin.Record;

internal sealed class VoxelBlock
{
    private const byte SolidAbove = 127; // the same limit the game's deposit detection uses

    public Vector3I Min;
    public Vector3I Size;
    /// <summary>x runs fastest, then y, then z. 0 = empty, otherwise material index + 1.</summary>
    public int[] Codes;

    public static int Code(byte content, byte material) => content > SolidAbove ? material + 1 : 0;

    /// <summary>The cells that are not empty: their code and their place, in cells.</summary>
    public IEnumerable<(int Code, Vector3D Cell)> Solid()
    {
        int index = 0;
        for (int z = 0; z < Size.Z; z++)
        for (int y = 0; y < Size.Y; y++)
        for (int x = 0; x < Size.X; x++)
        {
            int code = Codes[index++];
            if (code != 0) yield return (code, new Vector3D(Min.X + x, Min.Y + y, Min.Z + z));
        }
    }
}

internal static class VoxelAccess
{
    private static VoxelMaterialDefinitionPostProcessor materials;

    private static VoxelMaterialDefinitionPostProcessor Materials =>
        materials ??= Singleton<DefinitionManager>.Instance.GetPostProcessor<VoxelMaterialDefinitionPostProcessor>();

    public static VoxelStorageComponentBase Storage(Entity entity) => entity.FirstPart<VoxelStorageComponentBase>();

    /// <summary>False once the asteroid is unloaded.</summary>
    public static bool IsOpen(VoxelStorageComponentBase storage) =>
        storage.Storage is { Closed: false, MarkedForClose: false };

    public static string MaterialName(byte index) =>
        Materials.TryGetMaterialByIndex(index, out VoxelMaterialDefinition definition)
            ? OreNames.Short(definition.ToString()) ?? "?"
            : "unknown";

    /// <summary>The material of a solid cell's code.</summary>
    public static string MaterialOfCode(int code) => MaterialName((byte)(code - 1));

    /// <summary>The place of a world point in the storage, in full-detail cells (not rounded).</summary>
    public static Vector3D ToCells(VoxelStorageComponentBase storage, Vector3D world) =>
        WorldTransform.TransformInv(world, storage.ComputeCenteredTransform()) / storage.VoxelSize;

    /// <summary>The cells from min to max (inclusive) cut to the storage. Null if nothing of it is inside.</summary>
    public static VoxelBlock Read(VoxelStorageComponentBase storage, int lod, Vector3I min, Vector3I max)
    {
        if (!IsOpen(storage)) return null;
        Vector3I full = storage.Storage.Size;
        Vector3I low = new(Math.Max(min.X, 0), Math.Max(min.Y, 0), Math.Max(min.Z, 0));
        Vector3I high = new(Math.Min(max.X, (full.X >> lod) - 1), Math.Min(max.Y, (full.Y >> lod) - 1),
            Math.Min(max.Z, (full.Z >> lod) - 1));
        if (low.X > high.X || low.Y > high.Y || low.Z > high.Z) return null;

        Vector3I size = new(high.X - low.X + 1, high.Y - low.Y + 1, high.Z - low.Z + 1);
        StorageData data = new(size, StorageDataTypeFlags.ContentAndMaterial, sanitizeData: true, "LwAutoMiner");
        try
        {
            storage.ReadRange(ref data, StorageDataTypeFlags.ContentAndMaterial, lod, low, high);
            int[] codes = new int[size.X * size.Y * size.Z];
            int next = 0;
            for (int z = 0; z < size.Z; z++)
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                Vector3I cell = new(x, y, z);
                int index = data.ComputeLinear(in cell);
                codes[next++] = VoxelBlock.Code(data.Content(index), data.Material(index));
            }
            return new VoxelBlock { Min = low, Size = size, Codes = codes };
        }
        finally
        {
            data.Dispose();
        }
    }

    /// <summary>How many solid cells of each material lie within a sphere.</summary>
    public static SortedDictionary<string, int> CountInSphere(VoxelStorageComponentBase storage, int lod,
        Vector3D worldCentre, double radius)
    {
        VoxelView view = new(storage, lod);
        Vector3D centre = view.ToCells(worldCentre);
        double reach = radius / view.CellMetres;
        SortedDictionary<string, int> named = new(StringComparer.Ordinal);
        VoxelBlock block = view.Read(CellBox.Around(centre, centre, reach));
        if (block == null) return named;

        int[] byCode = new int[byte.MaxValue + 2]; // names are looked up once per material, not once per cell
        foreach ((int code, Vector3D cell) in block.Solid())
        {
            if ((cell - centre).Length() <= reach) byCode[code]++;
        }
        for (int code = 1; code < byCode.Length; code++)
        {
            if (byCode[code] == 0) continue;
            string name = MaterialOfCode(code);
            named[name] = named.GetValueOrDefault(name) + byCode[code];
        }
        return named;
    }
}
