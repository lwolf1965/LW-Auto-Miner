using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>The six axes of a grid and the rules that pick between them. Only vector maths from the game.</summary>
internal static class ShipAxes
{
    private const float MinCutDistance = 0.1f; // m; closer than this gives no direction

    /// <summary>Names are the grid's own. "forward" is not always the ship's nose.</summary>
    public static readonly IReadOnlyList<(Vector3 Axis, string Name)> All = new[]
    {
        (new Vector3(0, 0, -1), "forward"), (new Vector3(0, 0, 1), "backward"),
        (new Vector3(-1, 0, 0), "left"), (new Vector3(1, 0, 0), "right"),
        (new Vector3(0, 1, 0), "up"), (new Vector3(0, -1, 0), "down"),
    };

    /// <summary>The two grid axes across the given axis.</summary>
    public static (Vector3 A, Vector3 B) SideAxes(Vector3 axis) =>
        (axis.X != 0 ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0),
         axis.Z != 0 ? new Vector3(0, 1, 0) : new Vector3(0, 0, 1));

    /// <summary>The grid axis closest to a direction given in ship axes.</summary>
    public static (Vector3 Axis, string Name) NearestAxis(Vector3 local) =>
        All.OrderByDescending(a => Vector3.Dot(a.Axis, local)).First();

    /// <summary>
    /// The nose from the drills: for each drill, the way from its block to its cut, in ship axes. False if there are
    /// no drills, a cut is too close to give a direction, or the drills do not all give the same axis.
    /// </summary>
    public static bool TryNose(IEnumerable<Vector3> blockToCut, out Vector3 axis, out string name)
    {
        axis = default;
        name = null;
        Vector3 nose = default;
        string noseName = null;
        foreach (var toCut in blockToCut)
        {
            if (!(toCut.Length() >= MinCutDistance)) return false;
            var (drillAxis, drillName) = NearestAxis(toCut);
            if (noseName != null && drillAxis != nose) return false;
            nose = drillAxis;
            noseName = drillName;
        }
        if (noseName == null) return false;
        axis = nose;
        name = noseName;
        return true;
    }
}
