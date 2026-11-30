using System;
using System.Collections.Generic;
using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>The ore cells of one asteroid body inside a marker's box (on the world axes).</summary>
internal static class OreBox
{
    /// <summary>A bigger box than this (data cells over all bodies read) is not read: it would stall the game.</summary>
    public const long MaxCells = 6_000_000;

    /// <summary>
    /// Calls <paramref name="found"/> with the ore name and world place of every ore cell. Returns the data cells the
    /// box takes in this body; -1: more than <paramref name="allowed"/>, nothing read. <c>hasData</c>: some of the box
    /// is inside the body's data.
    /// </summary>
    public static long Visit(VoxelStorageComponentBase body, Vector3D centre, Vector3D half, long allowed,
        Action<string, Vector3D> found, out bool hasData)
    {
        hasData = false;
        VoxelView view = new(body);
        CellBox box = Cells(view, centre, half);
        if (box.Count > allowed) return -1;
        VoxelBlock data = view.Read(box);
        if (data == null) return 0;

        hasData = true;
        VoxelPlaces places = view.Places();
        Dictionary<int, string> names = new();
        foreach ((int code, Vector3D place) in data.Solid())
        {
            string name = NameOfOre(names, code);
            if (name == null) continue;
            Vector3D world = places.ToWorld(place);
            Vector3D inBox = world - centre;
            if (Math.Abs(inBox.X) > half.X || Math.Abs(inBox.Y) > half.Y || Math.Abs(inBox.Z) > half.Z) continue;
            found(name, world);
        }
        return box.Count;
    }

    /// <summary>Null: the material of the code is not an ore. Names are looked up once per code.</summary>
    private static string NameOfOre(Dictionary<int, string> names, int code)
    {
        if (names.TryGetValue(code, out string name)) return name;
        string material = VoxelAccess.MaterialOfCode(code);
        return names[code] = OreNames.IsOre(material) ? material : null;
    }

    /// <summary>The box is on the world axes and the data on the asteroid's: the cells around its eight corners.</summary>
    private static CellBox Cells(VoxelView view, Vector3D centre, Vector3D half)
    {
        Span<Vector3D> corners = stackalloc Vector3D[8];
        for (int i = 0; i < corners.Length; i++) corners[i] = view.ToCells(Corner(centre, half, i));
        return CellBox.Covering(corners);
    }

    /// <summary>Corner 0..7; the opposite one of <c>i</c> is <c>7 - i</c>.</summary>
    public static Vector3D Corner(Vector3D centre, Vector3D half, int i) =>
        centre + new Vector3D((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y,
            (i & 4) == 0 ? -half.Z : half.Z);
}
