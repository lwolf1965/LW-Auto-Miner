using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>Cut centres and box centres are those the miners of 29 Nov reported.</summary>
public static class ShipPointTests
{
    private static readonly Vector3 SixDrillBox = new(84.125f, 33.875f, 8.375f), Left = new(-1, 0, 0);

    private static Vector3[] SixDrills()
    {
        float x = 84.125f - 2.515f;
        return new[]
        {
            new Vector3(x, 33.125f, 5.875f), new Vector3(x, 33.125f, 8.375f), new Vector3(x, 33.125f, 10.875f),
            new Vector3(x, 35.125f, 10.875f), new Vector3(x, 35.125f, 5.875f), new Vector3(x, 35.125f, 8.375f)
        };
    }

    private static void Near(Vector3 expected, Vector3 got, string what) =>
        Assert.True((expected - got).Length() < 0.001f, $"{what}: expected {expected}, got {got}");

    public static void TheLineRunsThroughTheMiddleOfTheDrillsLevelWithTheBoxCentre() =>
        Near(new Vector3(84.125f, 34.125f, 8.375f), ShipPoint.Of(SixDrillBox, SixDrills(), Left), "six drills");

    public static void TheSignOfTheNoseAxisDoesNotMatter() =>
        Near(ShipPoint.Of(SixDrillBox, SixDrills(), Left), ShipPoint.Of(SixDrillBox, SixDrills(), -Left), "sign");

    public static void TwoDrillsGiveTheirMiddle() =>
        Near(new Vector3(0.375f, 0.875f, -0.875f), ShipPoint.Of(new Vector3(0.375f, 1.125f, -0.875f),
            new[] { new Vector3(-1.125f, 0.875f, 2.39f), new Vector3(1.875f, 0.875f, 2.39f) }, new Vector3(0, 0, 1)), "two");

    /// <summary>The middle of the area they cover, not the average place: more drills on one side change nothing.</summary>
    public static void MoreDrillsOnOneSideDoNotMoveThePoint() =>
        Near(new Vector3(1, 0, 0), ShipPoint.Of(new Vector3(1, 0, 0),
            new[] { new Vector3(3, -2, 0), new Vector3(3, 2, 0), new Vector3(3, 2, 0), new Vector3(3, 2, 0) },
            new Vector3(1, 0, 0)), "uneven");

    /// <summary>The place of the grid origin must not matter, however far from the ship it is.</summary>
    public static void AFarGridOriginMovesThePointWithTheShip()
    {
        Vector3 moved = new(-300, 150, 40);
        Vector3[] drills = SixDrills();
        for (int i = 0; i < drills.Length; i++) drills[i] += moved;
        Near(ShipPoint.Of(SixDrillBox, SixDrills(), Left) + moved, ShipPoint.Of(SixDrillBox + moved, drills, Left), "moved");
    }

    public static void APoseAtAPointKeepsTheRotation()
    {
        Quaternion turned = Quaternion.CreateFromAxisAngle(new Vector3(0, 1, 0), 1.2f);
        Pose grid = new(new Vector3D(1000, -50, 7), turned);
        Pose at = grid.At(SixDrillBox);
        Assert.True((at.Position - grid.ToWorld(SixDrillBox)).Length() < 0.001, "place");
        Assert.True(at.Orientation == turned, "rotation");
    }
}
