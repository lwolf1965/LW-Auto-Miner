using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Where every trip along one drill line starts drilling, and the drill plan made there. The first one is the pose at
/// the first remove or collect of the first trip: the ship has room to turn there, and the tunnel lies on its line, with
/// its roll.
/// </summary>
/// <param name="Plan">Measured from <paramref name="Start"/>.</param>
/// <param name="Line">The drill line, a unit vector.</param>
/// <param name="Marker">The ore marker the first trip flew to.</param>
internal sealed record SavePoint(DrillPlan Plan, Pose Start, Vector3 Line, Vector3D Marker)
{
    /// <summary>
    /// For a line beside the first one: the way from the first save point to <see cref="Start"/>, in world axes.
    /// </summary>
    public Vector3 Side { get; init; }

    /// <summary>
    /// The first save point, where the approach ends and the way home begins. A line beside the first one is reached
    /// from here by a sideways move, and left the same way.
    /// </summary>
    public Vector3D Gate => Start.Position - (Vector3D)Side;

    /// <summary>A marker farther than this from the first one is another deposit.</summary>
    public const double SameMarker = 5;

    public bool Serves(Vector3D marker) => (marker - Marker).Length() <= SameMarker;

    /// <summary>The way from a position to the drill line through the save point, across the line.</summary>
    public Vector3 Across(Vector3D position)
    {
        Vector3 way = WorldMath.Offset(position, Start.Position);
        return way - Line * Vector3.Dot(way, Line);
    }
}
