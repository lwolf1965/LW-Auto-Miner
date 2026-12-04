using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Cuts a big marker box into slabs that are read one at a time. Pure.</summary>
internal static class OreSlabs
{
    /// <summary>
    /// The box cut into <paramref name="count"/> slabs along its longest side, to read one slab at a time. One slab is
    /// the box itself. A slab ends a hair short of the next, so no cell is read twice.
    /// </summary>
    public static List<(Vector3D Centre, Vector3D Half)> Slabs(Vector3D centre, Vector3D half, int count)
    {
        List<(Vector3D, Vector3D)> slabs = new();
        if (count <= 1)
        {
            slabs.Add((centre, half));
            return slabs;
        }
        int axis = half.X >= half.Y && half.X >= half.Z ? 0 : half.Y >= half.Z ? 1 : 2;
        double side = axis == 0 ? half.X : axis == 1 ? half.Y : half.Z;
        double thick = 2 * side / count;
        for (int i = 0; i < count; i++)
        {
            double offset = -side + thick * (i + 0.5);
            double reach = thick / 2 - 1e-4;
            slabs.Add(axis switch
            {
                0 => (centre + new Vector3D(offset, 0, 0), new Vector3D(reach, half.Y, half.Z)),
                1 => (centre + new Vector3D(0, offset, 0), new Vector3D(half.X, reach, half.Z)),
                _ => (centre + new Vector3D(0, 0, offset), new Vector3D(half.X, half.Y, reach)),
            });
        }
        return slabs;
    }
}
