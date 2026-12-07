using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class DockApproachTests
{
    private static readonly Vector3 OutAxis = new(0, 1, 0);

    public static void AConnectorOutFromTheDockPointGoesIn()
    {
        Vector3 outward = new(0.888f, 0.414f, -0.196f);
        Vector3 way = -outward * 0.675f; // the dock point is further in
        Assert.True(DockApproach.Axis(way, outward, OutAxis) == -OutAxis, "thrust against the out axis");
    }

    public static void AConnectorBeyondTheDockPointComesBackOut()
    {
        // 7 Dec, M5: after the game's connector pull the ship was 0.65 m deeper than the dock point; the way to the
        // dock point pointed out, and the old code still thrust in (1.7 m/s in 3 steps: Stopped: too fast).
        Vector3 outward = new(0.888f, 0.414f, -0.196f);
        Vector3 way = outward * 0.675f;
        Assert.True(DockApproach.Axis(way, outward, OutAxis) == OutAxis, "thrust along the out axis");
    }

    public static void ASideOnlyOffsetKeepsTheWayIn()
    {
        Vector3 outward = new(1, 0, 0);
        Assert.True(DockApproach.Axis(new Vector3(0, 0.3f, 0), outward, OutAxis) == -OutAxis, "no along-component: in");
    }
}
