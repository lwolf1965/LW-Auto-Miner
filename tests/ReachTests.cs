using System;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class ReachTests
{
    private static readonly Vector3D Ahead = new(0, 0, 1);

    public static void ABallTouchesAPointAheadAfterTheGap()
    {
        Assert.True(Math.Abs(ReachRules.Touch(new Vector3D(0, 0, 10), Ahead, 2.6).Value - 7.4) < 1e-6);
        // To the side the ball reaches less far forwards: sqrt(2.6^2 - 2.4^2) = 1.
        Assert.True(Math.Abs(ReachRules.Touch(new Vector3D(2.4, 0, 10), Ahead, 2.6).Value - 9) < 1e-6);
    }

    public static void APointInTheBallIsTouchedNow() =>
        Assert.True(ReachRules.Touch(new Vector3D(1, 0, -1), Ahead, 2.6) == 0);

    public static void PointsBesideOrBehindAreNeverTouched()
    {
        Assert.True(ReachRules.Touch(new Vector3D(2.7, 0, 10), Ahead, 2.6) == null, "beside the path");
        Assert.True(ReachRules.Touch(new Vector3D(0, 0, -3), Ahead, 2.6) == null, "behind");
    }

    public static void TheReachBrakesToCircleSpeedBeforeTheMaterial()
    {
        Assert.True(ReachRules.Speed(12, 1, 0.15, 1, 0.25) == 1, "far: full speed");
        double near = ReachRules.Speed(2, 1, 0.15, 1, 0.25);
        Assert.True(near > 0.15 && near < 1, "braking");
        Assert.True(ReachRules.Speed(1, 1, 0.15, 1, 0.25) == 0.15);
        Assert.True(ReachRules.Speed(0, 1, 0.15, 1, 0.25) == 0.15);
    }
}
