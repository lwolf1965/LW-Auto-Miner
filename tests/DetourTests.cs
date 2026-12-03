using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>The way around the mother ship's box.</summary>
public static class DetourTests
{
    private static readonly Vector3D Lo = new(-10, -10, -60);
    private static readonly Vector3D Hi = new(10, 10, 60);

    public static void AWayThatMissesTheBoxIsLeftAlone() =>
        Assert.Equal(DetourKind.Clear, DetourMath.Plan(new Vector3D(50, 0, 0), new Vector3D(50, 0, 200), Lo, Hi).Kind);

    public static void AWayThroughTheBoxGoesAroundIt()
    {
        Vector3D from = new(40, 0, 0), to = new(-40, 0, 0);
        DetourResult result = DetourMath.Plan(from, to, Lo, Hi);
        Assert.Equal(DetourKind.Around, result.Kind);
        Vector3D narrowLo = new(Lo.X - result.Margin, Lo.Y - result.Margin, Lo.Z - result.Margin);
        Vector3D narrowHi = new(Hi.X + result.Margin, Hi.Y + result.Margin, Hi.Z + result.Margin);
        Assert.False(DetourMath.Crosses(from, result.Waypoints[0], narrowLo, narrowHi), "first part is clear");
        for (int i = 1; i < result.Waypoints.Length; i++)
            Assert.False(DetourMath.Crosses(result.Waypoints[i - 1], result.Waypoints[i], narrowLo, narrowHi), "middle part is clear");
        Assert.False(DetourMath.Crosses(result.Waypoints[^1], to, narrowLo, narrowHi), "last part is clear");
    }

    public static void AnEndInsideTheBoxHasNoPlan()
    {
        Assert.Equal(DetourKind.NoWay, DetourMath.Plan(new Vector3D(0, 0, 0), new Vector3D(-40, 0, 0), Lo, Hi).Kind);
        Assert.Equal(DetourKind.NoWay, DetourMath.Plan(new Vector3D(40, 0, 0), new Vector3D(0, 5, 0), Lo, Hi).Kind);
    }

    public static void ACloseEndUsesASmallerRoom()
    {
        // 12 m off the box face: inside the widest room (15 m), outside the real box.
        DetourResult result = DetourMath.Plan(new Vector3D(22, 0, 0), new Vector3D(-40, 0, 0), Lo, Hi);
        Assert.Equal(DetourKind.Around, result.Kind);
        Assert.True(result.Margin < 15, "a smaller room than the widest");
    }
}
