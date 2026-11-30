using System;
using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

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

    /// <summary>A part of a flight direction below this is left to the side inputs.</summary>
    private const float SmallestMovePart = 0.05f;

    /// <summary>
    /// Two unit vectors across <paramref name="axis"/> and across each other. For a grid axis these are grid axes; for a
    /// slanted one, one of them is slanted too.
    /// </summary>
    public static (Vector3 A, Vector3 B) SideAxes(Vector3 axis)
    {
        if (IsGridAxis(axis))
            return (axis.X != 0 ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0),
                    axis.Z != 0 ? new Vector3(0, 1, 0) : new Vector3(0, 0, 1));
        float x = Math.Abs(axis.X), y = Math.Abs(axis.Y), z = Math.Abs(axis.Z);
        Vector3 least = z <= x && z <= y ? new Vector3(0, 0, 1) : y <= x ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0);
        Vector3 a = Vector3.Normalize(Vector3.Cross(axis, least));
        return (a, Vector3.Normalize(Vector3.Cross(axis, a)));
    }

    public static bool IsGridAxis(Vector3 axis) =>
        (axis.X != 0 ? 1 : 0) + (axis.Y != 0 ? 1 : 0) + (axis.Z != 0 ? 1 : 0) == 1;

    /// <summary>
    /// The axis to thrust along for a flight direction in ship axes: very small parts of it are dropped, so that a
    /// direction close to a grid axis gives exactly that axis.
    /// </summary>
    public static Vector3 MoveAxis(Vector3 local)
    {
        Vector3 unit = Vector3.Normalize(local);
        Vector3 kept = new(Kept(unit.X), Kept(unit.Y), Kept(unit.Z));
        return IsGridAxis(kept) ? new Vector3(Math.Sign(kept.X), Math.Sign(kept.Y), Math.Sign(kept.Z))
            : Vector3.Normalize(kept);
    }

    private static float Kept(float part) => Math.Abs(part) < SmallestMovePart ? 0 : part;

    /// <summary>The grid axes that make up <paramref name="axis"/>, as for the faces of the ship box that lead.</summary>
    public static IEnumerable<Vector3> PartsOf(Vector3 axis)
    {
        if (axis.X != 0) yield return new Vector3(Math.Sign(axis.X), 0, 0);
        if (axis.Y != 0) yield return new Vector3(0, Math.Sign(axis.Y), 0);
        if (axis.Z != 0) yield return new Vector3(0, 0, Math.Sign(axis.Z));
    }

    /// <summary>For the log: a grid axis by its name, a slanted one by the names of its parts.</summary>
    public static string NameOf(Vector3 axis) => string.Join("+", PartsOf(axis).Select(part => NearestAxis(part).Name));

    public static (Vector3 Axis, string Name) NearestAxis(Vector3 local) =>
        All.OrderByDescending(a => Vector3.Dot(a.Axis, local)).First();

    /// <summary>
    /// The way from each drill's block to its cut, in ship axes. False without drills, with a cut too close to tell, or
    /// when they disagree.
    /// </summary>
    public static bool TryNose(IEnumerable<Vector3> blockToCut, out Vector3 axis, out string name)
    {
        axis = default;
        name = null;
        Vector3 nose = default;
        string noseName = null;
        foreach (Vector3 toCut in blockToCut)
        {
            if (!(toCut.Length() >= MinCutDistance)) return false;
            (Vector3 drillAxis, string drillName) = NearestAxis(toCut);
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
