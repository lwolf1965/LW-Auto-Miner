using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class SegmentBoxTests
{
    private static readonly Vector3 Half = new(5, 5, 5);

    public static void AMoveThroughTheBoxHitsIt() =>
        Assert.True(SegmentBox.Hits(new Vector3D(-20, 0, 0), new Vector3D(20, 0, 0), Vector3D.Zero, Quaternion.Identity, Half),
            "through the middle");

    public static void AMovePastTheBoxMissesIt() =>
        Assert.False(SegmentBox.Hits(new Vector3D(-20, 8, 0), new Vector3D(20, 8, 0), Vector3D.Zero, Quaternion.Identity, Half),
            "beside it");

    public static void AMoveThatStopsShortMissesIt() =>
        Assert.False(SegmentBox.Hits(new Vector3D(-20, 0, 0), new Vector3D(-8, 0, 0), Vector3D.Zero, Quaternion.Identity, Half),
            "ends before the box");

    public static void AMoveFromInsideHitsIt() =>
        Assert.True(SegmentBox.Hits(Vector3D.Zero, new Vector3D(30, 0, 0), Vector3D.Zero, Quaternion.Identity, Half),
            "starts inside");

    public static void TheBoxTurnsWithItsOrientation()
    {
        // A long thin box along x, turned a quarter round z: it lies along y now.
        Vector3 thin = new(20, 1, 1);
        Quaternion turn = Quaternion.CreateFromAxisAngle(new Vector3(0, 0, 1), (float)(System.Math.PI / 2));
        Assert.True(SegmentBox.Hits(new Vector3D(0, 15, -5), new Vector3D(0, 15, 5), Vector3D.Zero, turn, thin), "crosses it along y");
        Assert.False(SegmentBox.Hits(new Vector3D(15, 0, -5), new Vector3D(15, 0, 5), Vector3D.Zero, turn, thin), "beside it along x");
    }
}
