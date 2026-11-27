using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

internal static class RecordTests
{
    private static readonly Vector3D Centre = new(100, 0, 0);
    private static readonly Vector3D Size = new(10, 20, 30);

    public static void InsideTheBoxTheDistanceIsZero()
    {
        Assert.True(RecordMath.DistanceToBox(Centre, Centre, Size) == 0, "centre");
        Assert.True(RecordMath.DistanceToBox(new Vector3D(105, 10, 15), Centre, Size) == 0, "corner");
    }

    public static void OutsideOneFaceTheDistanceIsToThatFace()
    {
        Assert.True(RecordMath.DistanceToBox(new Vector3D(85, 0, 0), Centre, Size) == 10, "before the x face");
        Assert.True(RecordMath.DistanceToBox(new Vector3D(100, 0, -25), Centre, Size) == 10, "before the z face");
    }

    public static void OutsideTwoFacesTheDistanceIsToTheEdge()
    {
        var distance = RecordMath.DistanceToBox(new Vector3D(108, 14, 0), Centre, Size);
        Assert.True(distance > 4.999 && distance < 5.001, "3 and 4 give 5");
    }

    public static void RayDirectionsAreUnitVectorsInAllDirections()
    {
        var sum = Vector3.Zero;
        var octants = new System.Collections.Generic.HashSet<(bool, bool, bool)>();
        for (var i = 0; i < 1000; i++)
        {
            var direction = RayDirections.Get(i, 1000);
            Assert.True(System.Math.Abs(direction.Length() - 1) < 0.001, "unit length");
            sum += direction;
            octants.Add((direction.X > 0, direction.Y > 0, direction.Z > 0));
        }
        Assert.Equal(8, octants.Count);
        Assert.True(sum.Length() < 5, "spread evenly, so they nearly cancel");
    }

    public static void MapRunsAreCounted()
    {
        Assert.Equal("3:0 1:5 2:0", RunLength.Encode(new[] { 0, 0, 0, 5, 0, 0 }));
        Assert.Equal("1:7", RunLength.Encode(new[] { 7 }));
        Assert.Equal("", RunLength.Encode(System.Array.Empty<int>()));
    }

    public static void ACheckThatKeepsFailingIsSwitchedOff()
    {
        var check = new RecordCheck("test");
        var runs = 0;
        var reports = 0;
        for (var i = 0; i < 6; i++)
        {
            check.Run(() => { runs++; throw new System.InvalidOperationException("x"); }, _ => reports++);
        }
        Assert.Equal(3, runs);
        Assert.Equal(3, reports);
        Assert.True(check.TakeCost().EndsWith("OFF"), "shown as off");
    }

    public static void ARecordingStartsOnlyWhenWanted()
    {
        var window = new RecordWindow(10);
        Assert.False(window.Step(false, 1));
        Assert.True(window.Step(true, 1));
    }

    public static void AShortBreakDoesNotEndTheRecording()
    {
        var window = new RecordWindow(10);
        window.Step(true, 1);
        Assert.True(window.Step(false, 9));
        Assert.True(window.Step(true, 1));
        Assert.True(window.Step(false, 9));
    }

    public static void TheRecordingEndsAfterTheGraceTime()
    {
        var window = new RecordWindow(10);
        window.Step(true, 1);
        Assert.True(window.Step(false, 6));
        Assert.False(window.Step(false, 4));
        Assert.False(window.Open);
    }
}
