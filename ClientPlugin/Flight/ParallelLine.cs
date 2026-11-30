using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Which side of the first line a new line lies on, seen along the drills with the ship's up on top.</summary>
internal enum LineSide { Up, Down, Left, Right }

/// <summary>
/// The size of the space across the drill line that the collect cuts pass over: all cuts, at every place the nose circle
/// puts them. Metres.
/// </summary>
internal readonly record struct DrillArea(double Width, double Height)
{
    /// <param name="cuts">Each cut: from the ship's position to its centre in ship axes, and its radius.</param>
    /// <param name="cone">The angle of the nose circle, radians.</param>
    public static DrillArea Of(IEnumerable<(Vector3 Centre, double Radius)> cuts, Vector3 noseAxis, double cone)
    {
        Vector3 right = ParallelLine.Axis(LineSide.Right, noseAxis);
        Vector3 up = ParallelLine.Axis(LineSide.Up, noseAxis);
        double left = double.PositiveInfinity, rightMost = double.NegativeInfinity;
        double bottom = double.PositiveInfinity, top = double.NegativeInfinity;
        foreach ((Vector3 centre, double radius) in cuts)
        foreach ((Vector3 across, double _) in CollectSweep.Places(centre, Quaternion.Identity, noseAxis, noseAxis, cone))
        {
            double x = Vector3.Dot(across, right);
            double y = Vector3.Dot(across, up);
            left = Math.Min(left, x - radius);
            rightMost = Math.Max(rightMost, x + radius);
            bottom = Math.Min(bottom, y - radius);
            top = Math.Max(top, y + radius);
        }
        return new DrillArea(rightMost - left, top - bottom);
    }
}

/// <summary>
/// A new drill line runs beside the first one: same direction and rotation, moved up, down, left or right. Pure maths
/// (only vector types from the game).
/// </summary>
internal static class ParallelLine
{
    /// <summary>The way to a side, in ship axes. A nose that points up or down takes the ship's backward as up.</summary>
    public static Vector3 Axis(LineSide side, Vector3 noseAxis)
    {
        Vector3 up = noseAxis.Y == 0 ? new Vector3(0, 1, 0) : new Vector3(0, 0, 1);
        Vector3 right = Vector3.Cross(noseAxis, up);
        return side switch
        {
            LineSide.Up => up,
            LineSide.Down => -up,
            LineSide.Left => -right,
            _ => right
        };
    }

    /// <summary>
    /// How far the new line lies from the first one: a share of the drilling area, of its height up and down, of its
    /// width to the left and right.
    /// </summary>
    public static double Distance(LineSide side, DrillArea area, double share) =>
        share * (side is LineSide.Up or LineSide.Down ? area.Height : area.Width);
}
