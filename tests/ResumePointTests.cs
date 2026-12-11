using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class ResumePointTests
{
    private static readonly Vector3 None = Vector3.Zero;

    /// <summary>The numbers of line 1 in the run of 29 Nov: collect from 50.4, full at 75.2.</summary>
    public static void AFullReturnIsKeptAndTheDrillsStartShortOfIt()
    {
        ResumePoint point = ResumePoint.After(null, 75.2, None, (50.4, None));
        Assert.True(point.Depth == 75.2 && point.CollectDepth == 50.4, "kept");
        Assert.True(point.StartDepth == 75.2 - MiningScenario.ResumeShort, "collect starts short of it");
        Assert.True(point.RaysDepth == 50.4 - MiningScenario.ResumeShort, "the rays stop short of the collected part");
    }

    public static void TheNextTripKeepsWhereCollectingFirstBegan()
    {
        ResumePoint first = ResumePoint.After(null, 75.2, None, (50.4, None));
        ResumePoint second = ResumePoint.After(first, 85.4, new Vector3(0.1f, 0, 0), (73.2, None));
        Assert.True(second.CollectDepth == 50.4, "first collect depth stays");
        Assert.True(second.Depth == 85.4 && second.Shift.X == 0.1f, "deeper point and its shift");
    }

    public static void AShorterOrNeverCollectingTripChangesNothing()
    {
        ResumePoint first = ResumePoint.After(null, 75.2, None, (50.4, None));
        Assert.True(ResumePoint.After(first, 60, None, (50.4, None)) == first, "called home on the way in");
        Assert.True(ResumePoint.After(first, 30, None, null) == first, "never collected");
        Assert.True(ResumePoint.After(null, 30, None, null) == null, "nothing to keep");
    }

    public static void ANewOrFinishedLineHasNoPoint()
    {
        LineBook book = new(new SavePoint(new DrillPlan(0, 60, 3, 57), new Pose(Vector3D.Zero, Quaternion.Identity),
            new Vector3(0, 0, -1), Vector3D.Zero));
        book.Stopped(40, None, (20, None));
        Assert.True(book.Resume is { Depth: 40 }, "kept in the book");
        book.FinishCurrent();
        Assert.True(book.Resume == null, "finished");
        book.Stopped(41, None, (20, None));
        Assert.True(book.Resume == null, "a finished line takes no point");
        book.Begin(new LinePlace(1, -1));
        Assert.True(book.Resume == null, "new line");
        book.Stopped(30, None, (10, None));
        Assert.True(book.Resume is { Depth: 30, CollectDepth: 10 }, "the new line has its own");
    }

    public static void AtTheResumePointCollectingStarts()
    {
        Assert.True(Transitions.Next(FlightState.TunnelFlight, FlightSignal.AtResumePoint) == FlightState.DrillCollect,
            "collect, not remove");
    }

    public static void AMinerAtTheEndOfItsLineIsNotAProblemOfTheTunnel()
    {
        Assert.True(ResumeRules.AtLineEnd(59.738, 60), "11 Dec: M5 at 59.7 of 60.0 m");
        Assert.True(!ResumeRules.AtLineEnd(30, 60), "half way");
        Assert.True(ResumeRules.TunnelProblem(0.04, 6.9, 59.738, 60, false) != null, "the tunnel rule alone still says no");
    }
}
