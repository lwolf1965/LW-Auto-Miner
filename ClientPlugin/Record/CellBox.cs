using Keen.VRage.Library.Mathematics;
using System;

namespace ClientPlugin.Record;

/// <summary>A box of whole data cells, both corners included. Pure.</summary>
internal readonly record struct CellBox(Vector3I Min, Vector3I Max)
{
    public long Count => (Max.X - Min.X + 1L) * (Max.Y - Min.Y + 1) * (Max.Z - Min.Z + 1);

    /// <summary>The cell that a point given in cells lies in.</summary>
    public static Vector3I Floor(Vector3D point) => new(Down(point.X), Down(point.Y), Down(point.Z));

    /// <summary>The cells from low to high; cells that are only partly inside count.</summary>
    public static CellBox Covering(Vector3D low, Vector3D high) =>
        new(Floor(low), new Vector3I(Up(high.X), Up(high.Y), Up(high.Z)));

    /// <summary>The box around all of the points.</summary>
    public static CellBox Covering(ReadOnlySpan<Vector3D> points)
    {
        Vector3D low = points[0], high = points[0];
        foreach (Vector3D point in points)
        {
            low = Vector3D.Min(low, point);
            high = Vector3D.Max(high, point);
        }
        return Covering(low, high);
    }

    /// <summary>The box around the straight way from a to b, wider by reach on every side.</summary>
    public static CellBox Around(Vector3D a, Vector3D b, double reach)
    {
        Vector3D margin = new(reach, reach, reach);
        return Covering(Vector3D.Min(a, b) - margin, Vector3D.Max(a, b) + margin);
    }

    private static int Down(double value) => (int)Math.Floor(value);

    private static int Up(double value) => (int)Math.Ceiling(value);
}
