using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal readonly record struct Pose(Vector3D Position, Quaternion Orientation)
{
    public Vector3D ToWorld(Vector3 local) => Position + (Vector3D)Vector3.Transform(local, Orientation);
    public Vector3 ToLocal(Vector3D world) =>
        Vector3.Transform((Vector3)(world - Position), Quaternion.Inverse(Orientation));
}

/// <summary>Where the docked miner belongs, in the world as the mother ship stands now.</summary>
/// <param name="Position">The miner's grid position when docked.</param>
/// <param name="Orientation">The miner's rotation when docked.</param>
/// <param name="Pivot">The point of the miner's connector when docked.</param>
/// <param name="Outward">The direction from the dock straight out.</param>
internal readonly record struct DockedPlace(Vector3D Position, Quaternion Orientation, Vector3D Pivot, Vector3 Outward);

/// <summary>
/// The docked position of the miner, remembered relative to the mother ship at the start of a trip, so that it is
/// still right when the mother ship has crept or turned a little. Pure maths.
/// </summary>
internal sealed record DockPose(
    Vector3 PivotInMother, Quaternion OrientationInMother, Vector3 PivotInShip, Vector3 OutAxis, Vector3 BoxCentreInShip)
{
    public static DockPose Capture(Pose mother, Pose miner, Vector3D pivot, Vector3 outAxis, Vector3 boxCentreInShip) =>
        new(mother.ToLocal(pivot), Quaternion.Normalize(Quaternion.Inverse(mother.Orientation) * miner.Orientation),
            miner.ToLocal(pivot), outAxis, boxCentreInShip);

    public DockedPlace Place(Pose mother)
    {
        var orientation = Quaternion.Normalize(mother.Orientation * OrientationInMother);
        var pivot = mother.ToWorld(PivotInMother);
        var position = pivot - (Vector3D)Vector3.Transform(PivotInShip, orientation);
        return new DockedPlace(position, orientation, pivot, Vector3.Transform(OutAxis, orientation));
    }

    /// <summary>Where the middle of the ship box is when the docked miner is moved this far straight out.</summary>
    public Vector3D BoxCentreOut(Pose mother, double distance)
    {
        var place = Place(mother);
        return new Pose(place.Position, place.Orientation).ToWorld(BoxCentreInShip) +
               (Vector3D)(place.Outward * (float)distance);
    }

    /// <summary>The part of the way from the connector to the dock point that goes across the dock line.</summary>
    public static Vector3 Across(Vector3D pivotNow, in DockedPlace place)
    {
        var way = (Vector3)(place.Pivot - pivotNow);
        return way - place.Outward * Vector3.Dot(way, place.Outward);
    }
}
