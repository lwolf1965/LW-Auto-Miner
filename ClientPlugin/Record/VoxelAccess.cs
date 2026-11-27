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
}

internal static class VoxelAccess
{
    private static VoxelMaterialDefinitionPostProcessor materials;

    private static VoxelMaterialDefinitionPostProcessor Materials =>
        materials ??= Singleton<DefinitionManager>.Instance.GetPostProcessor<VoxelMaterialDefinitionPostProcessor>();

    /// <summary>Looks through the component list: asking an entity for a component by a base type found nothing before.</summary>
    public static VoxelStorageComponentBase Storage(Entity entity)
    {
        foreach (var component in entity.Components)
        {
            if (component is VoxelStorageComponentBase storage) return storage;
        }
        return null;
    }

    /// <summary>False once the asteroid is unloaded.</summary>
    public static bool IsOpen(VoxelStorageComponentBase storage) =>
        storage.Storage is { Closed: false, MarkedForClose: false };

    public static string MaterialName(byte index) =>
        Materials.TryGetMaterialByIndex(index, out var definition)
            ? OreNames.Short(definition.ToString()) ?? "?"
            : "unknown";

    /// <summary>The place of a world point in the storage, in full-detail cells (not rounded).</summary>
    public static Vector3D ToCells(VoxelStorageComponentBase storage, Vector3D world) =>
        WorldTransform.TransformInv(world, storage.ComputeCenteredTransform()) / storage.VoxelSize;

    /// <summary>The cells from min to max (inclusive) cut to the storage. Null if nothing of it is inside.</summary>
    public static VoxelBlock Read(VoxelStorageComponentBase storage, int lod, Vector3I min, Vector3I max)
    {
        if (!IsOpen(storage)) return null;
        var full = storage.Storage.Size;
        var low = new Vector3I(Math.Max(min.X, 0), Math.Max(min.Y, 0), Math.Max(min.Z, 0));
        var high = new Vector3I(Math.Min(max.X, (full.X >> lod) - 1), Math.Min(max.Y, (full.Y >> lod) - 1),
            Math.Min(max.Z, (full.Z >> lod) - 1));
        if (low.X > high.X || low.Y > high.Y || low.Z > high.Z) return null;

        var size = new Vector3I(high.X - low.X + 1, high.Y - low.Y + 1, high.Z - low.Z + 1);
        var data = new StorageData(size, StorageDataTypeFlags.ContentAndMaterial, sanitizeData: true, "LwAutoMiner");
        try
        {
            storage.ReadRange(ref data, StorageDataTypeFlags.ContentAndMaterial, lod, low, high);
            var codes = new int[size.X * size.Y * size.Z];
            var next = 0;
            for (var z = 0; z < size.Z; z++)
            for (var y = 0; y < size.Y; y++)
            for (var x = 0; x < size.X; x++)
            {
                var cell = new Vector3I(x, y, z);
                var index = data.ComputeLinear(in cell);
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
        var cell = storage.VoxelSize * (1 << lod);
        var centre = ToCells(storage, worldCentre) / (1 << lod);
        var reach = radius / cell;
        var min = new Vector3I((int)Math.Floor(centre.X - reach), (int)Math.Floor(centre.Y - reach), (int)Math.Floor(centre.Z - reach));
        var max = new Vector3I((int)Math.Ceiling(centre.X + reach), (int)Math.Ceiling(centre.Y + reach), (int)Math.Ceiling(centre.Z + reach));
        var named = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var block = Read(storage, lod, min, max);
        if (block == null) return named;

        var byCode = new int[byte.MaxValue + 2]; // names are looked up once per material, not once per cell

        var next = 0;
        for (var z = 0; z < block.Size.Z; z++)
        for (var y = 0; y < block.Size.Y; y++)
        for (var x = 0; x < block.Size.X; x++)
        {
            var code = block.Codes[next++];
            if (code == 0) continue;
            var offset = new Vector3D(block.Min.X + x, block.Min.Y + y, block.Min.Z + z) - centre;
            if (offset.Length() <= reach) byCode[code]++;
        }
        for (var code = 1; code < byCode.Length; code++)
        {
            if (byCode[code] == 0) continue;
            var name = MaterialName((byte)(code - 1));
            named[name] = named.GetValueOrDefault(name) + byCode[code];
        }
        return named;
    }
}
