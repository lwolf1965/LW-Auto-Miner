using System;
using System.Linq;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class NewLineTests
{
    private static readonly Vector3 Nose = new(0, 0, -1);
    private static readonly Vector3 Backward = new(0, 0, 1);

    /// <summary>The two drills of the test ship, from its grid origin (29 Nov log), nose backward.</summary>
    private static readonly (Vector3 Centre, double Radius)[] TestShip =
    {
        (new Vector3(1.875f, 0.875f, 2.39f), 2.6), (new Vector3(-1.125f, 0.875f, 2.39f), 2.6)
    };

    public static void TheViaRouteBacksOutOnlyAsFarAsItMust()
    {
        double[] backs = { 4, 8, 12 };
        Assert.True(ViaChoice.Shortest(backs, _ => true, b => b >= 8, _ => true) == 8, "first distance with room across");
        Assert.True(ViaChoice.Shortest(backs, _ => true, _ => true, _ => true) == 4, "the shortest one when all is clear");
        Assert.True(ViaChoice.Shortest(backs, _ => true, b => b >= 8, b => b >= 12) == 12, "the way in must be clear too");
    }

    public static void TheViaRouteGivesUpWhenTheWayBackIsBlockedOrThereIsNoRoom()
    {
        double[] backs = { 4, 8, 12 };
        Assert.True(ViaChoice.Shortest(backs, b => b < 8, b => b >= 8, _ => true) == null, "farther back is blocked too");
        Assert.True(ViaChoice.Shortest(backs, _ => true, _ => false, _ => true) == null, "no room across at any distance");
        Assert.True(ViaChoice.Shortest(System.Array.Empty<double>(), _ => true, _ => true, _ => true) == null, "no distances");
    }

    public static void TheSidesAreSeenAlongTheDrills()
    {
        Assert.True(ParallelLine.Axis(LineSide.Up, Nose) == new Vector3(0, 1, 0), "up");
        Assert.True(ParallelLine.Axis(LineSide.Right, Nose) == new Vector3(1, 0, 0), "nose forward: grid right");
        Assert.True(ParallelLine.Axis(LineSide.Right, Backward) == new Vector3(-1, 0, 0), "nose backward: grid left");
        foreach (Vector3 nose in new[] { Nose, Backward, new Vector3(0, 1, 0), new Vector3(1, 0, 0) })
        {
            foreach (LineSide side in Enum.GetValues<LineSide>())
                Assert.True(Vector3.Dot(ParallelLine.Axis(side, nose), nose) == 0, "across the nose");
            Assert.True(ParallelLine.Axis(LineSide.Up, nose) == -ParallelLine.Axis(LineSide.Down, nose), "opposite");
            Assert.True(ParallelLine.Axis(LineSide.Left, nose) == -ParallelLine.Axis(LineSide.Right, nose), "opposite");
        }
    }

    public static void TheDrillingAreaIsAllThatTheCutsPassOverWithTheNoseCircle()
    {
        DrillArea straight = DrillArea.Of(TestShip, Backward, 0);
        Assert.True(Math.Abs(straight.Width - 8.2) < 0.01, $"two cuts side by side: {straight.Width}");
        Assert.True(Math.Abs(straight.Height - 5.2) < 0.01, $"one cut high: {straight.Height}");
        DrillArea circled = DrillArea.Of(TestShip, Backward, 10 * Math.PI / 180);
        Assert.True(circled.Width > 8.9 && circled.Width < 9.4, $"width with the circle: {circled.Width}");
        Assert.True(circled.Height > 5.8 && circled.Height < 6.3, $"height with the circle: {circled.Height}");
    }

    public static void ANewLineLiesAShareOfTheAreaAway()
    {
        DrillArea area = new(9, 6);
        Assert.Equal(4.5, ParallelLine.Distance(LineSide.Up, area, 0.75), "height");
        Assert.Equal(4.5, ParallelLine.Distance(LineSide.Down, area, 0.75), "height");
        Assert.Equal(6.75, ParallelLine.Distance(LineSide.Left, area, 0.75), "width");
        Assert.Equal(6.75, ParallelLine.Distance(LineSide.Right, area, 0.75), "width");
    }

    public static void ALineBesideTheFirstIsLeftToTheFirstSavePoint()
    {
        SavePoint first = Point();
        Assert.True((first.Gate - first.Start.Position).Length() == 0, "the first one is its own");
        SavePoint beside = first with
        {
            Start = new Pose(new Vector3D(0, -4.5, 0), Quaternion.Identity), Side = new Vector3(0, -4.5f, 0)
        };
        Assert.True((beside.Gate - first.Start.Position).Length() < 0.001, "back to the first");
    }

    private static SavePoint Point() => new(new DrillPlan(0, 60, 3, 57),
        new Pose(default, Quaternion.Identity), Nose, default);

    private static LineBook Book() => new(Point());

    private static readonly LinePlace Right = new(1, 0), Left = new(-1, 0), Down = new(0, -1), Corner = new(1, -1);

    public static void AMinedFirstLineIsLeftForABetterPlace()
    {
        LineArray array = Places();
        array.Remember(LinePlace.First, 213);
        array.Remember(Right, 160);
        array.Remember(Left, 482);
        Assert.True(array.FirstIsPoor(20, 2), "482 against 213");
        array = Places();
        array.Remember(LinePlace.First, 300);
        array.Remember(Left, 482);
        Assert.False(array.FirstIsPoor(20, 2), "not twice as many");
        array = Places();
        array.Remember(LinePlace.First, 0);
        array.Remember(Left, 10);
        Assert.False(array.FirstIsPoor(20, 2), "below the minimum");
    }

    private static LineArray Places() => new(6.9, 4.68, new[] { Right, Left, Down, Corner, new LinePlace(2, 0) });

    public static void APlaceIsNamedByItsStepsFromTheFirstLine()
    {
        Assert.Equal("centre", LinePlace.First.Name, "first");
        Assert.Equal("right 1 down 1", Corner.Name, "corner");
        Assert.Equal("left 2 up 3", new LinePlace(-2, 3).Name, "far");
    }

    public static void TheArrayHasEveryReachablePlaceAndTheFirst()
    {
        LineArray array = Places();
        Assert.Equal(6, array.All.Count, "five and the first");
        Assert.Near(8.3375, array.Distance(LinePlace.First, Corner), "a corner is slanted");
        Assert.Near(13.8, array.Distance(Left, Right), "across the first line");
    }

    public static void ThePlaceWithTheMostCellsIsBestAndOfEqualOnesTheNearest()
    {
        LineArray array = Places();
        array[LinePlace.First].Status = PlaceStatus.Drilled;
        Assert.Equal<LinePlace?>(null, array.Best(LinePlace.First), "nothing counted yet");
        array.Counted(Right, 200, 30);
        array.Counted(Left, 240, 30);
        array.Counted(Down, 100, 30);
        Assert.Equal<LinePlace?>(Left, array.Best(LinePlace.First), "most cells");
        array.Counted(Down, 240, 30);
        Assert.Equal<LinePlace?>(Down, array.Best(LinePlace.First), "4.68 m is nearer than 6.9 m");
        Assert.Equal<LinePlace?>(Left, array.Best(new LinePlace(-1, 0)), "seen from the left one");
    }

    public static void APlaceUnderThirtyCellsIsSkippedForGood()
    {
        const int minimum = LineSettings.DefaultMinCells;
        Assert.Equal(30, minimum, "the default minimum");
        LineArray array = Places();
        array.Counted(Right, 30, minimum);
        array.Counted(Left, 29, minimum);
        Assert.Equal(PlaceStatus.Waiting, array[Right].Status, "thirty are enough");
        Assert.Equal(PlaceStatus.Skipped, array[Left].Status, "29 are too few");
        Assert.False(array.Waiting.Contains(Left), "not counted again");
        Assert.Equal<LinePlace?>(Right, array.Best(LinePlace.First), "only the other one");
    }

    public static void TheFirstCountIsKeptAndDecidesNothing()
    {
        LineArray array = Places();
        array.Remember(Right, 500);
        Assert.Equal<LinePlace?>(null, array.Best(LinePlace.First), "remembered only");
        array.Counted(Right, 80, 30);
        Assert.Equal<int?>(500, array[Right].FirstCount, "kept");
        Assert.Equal<int?>(80, array[Right].Cells, "the new one");
    }

    public static void TheMapShowsTheTopRowFirstWithCountsAndMarks()
    {
        LineArray array = new(6.9, 4.68, new[] { Right, Left, Down });
        array[LinePlace.First].Status = PlaceStatus.Drilled;
        array.Remember(LinePlace.First, 600);
        array.Counted(Left, 12, 30);
        array.Counted(Right, 200, 30);
        array.Counted(Down, 90, 30);
        array[Down].Status = PlaceStatus.Blocked;
        string[] map = array.Map().ToArray();
        Assert.Equal("columns      -1      0      1", map[0], "columns");
        Assert.Equal("row   0     12-   600D   200 ", map[1], "the first line's row");
        Assert.Equal("row  -1       .    90X      .", map[2], "below");
    }

    public static void ADepositTakesLinesUntilTheBookIsClosed()
    {
        LineBook book = Book();
        book.Use(Places());
        Assert.Equal(PlaceStatus.Drilling, book.Array[LinePlace.First].Status, "the first line");
        book.FinishCurrent();
        Assert.True(book.CurrentDone && book.CanAdd, "another one");
        foreach (LinePlace place in new[] { Down, Left, Right, Corner })
        {
            book.Begin(place);
            Assert.False(book.CurrentDone, "the new one is not done");
            Assert.False(book.Array.Waiting.Contains(place), "used");
        }
        Assert.Equal(5, book.Count, "no limit of three");
        Assert.True(book.CanAdd, "still open");
        Assert.Equal(PlaceStatus.Drilled, book.Array[Right].Status, "left behind");
        Assert.Equal(Corner, book.Current, "the newest");
        book.Block(new LinePlace(2, 0));
        book.Close();
        Assert.False(book.CanAdd, "closed");
        Assert.Equal(PlaceStatus.Blocked, book.Array[new LinePlace(2, 0)].Status, "blocked");
    }

    public static void AnArrayBuiltAfterTheFirstLineIsDoneMarksItDrilled()
    {
        LineBook book = Book();
        book.FinishCurrent();
        book.Use(Places());
        Assert.Equal(PlaceStatus.Drilled, book.Array[LinePlace.First].Status, "done before the array");
    }

    public static void TheWayBackGoesStraightWhereItIsClearElseAlongTheMovesFlown()
    {
        Vector3 a = new(0, -4.68f, 0), b = new(6.9f, -4.68f, 0), c = new(6.9f, 4.68f, 0);
        LineRoute route = new();
        Assert.True(route.AtFirst, "starts at the first save point");
        route.Arrived(a);
        route.Arrived(b);
        route.Arrived(c);
        route.Arrived(c);
        Assert.Equal(4, route.Stops.Count, "the same stop once");
        Assert.True(route.NextBack(_ => true) == Vector3.Zero, "straight");
        Assert.True(route.NextBack(stop => stop == a) == a, "the farthest back that is clear");
        Assert.True(route.NextBack(_ => false) == b, "none: back the way it came");
        route.Arrived(b);
        Assert.Equal(3, route.Stops.Count, "shorter");
        route.Arrived(Vector3.Zero);
        Assert.True(route.AtFirst, "home");
    }

    public static void NextToTheFirstSavePointTheWayBackIsThatOneMove()
    {
        LineRoute route = new();
        route.Arrived(new Vector3(6.9f, 0, 0));
        Assert.True(route.NextBack(_ => false) == Vector3.Zero, "it was flown");
    }

    public static void ANewLineIsPickedAtTheSavePointAndDrillingGoesOnFromThere()
    {
        Assert.Equal(FlightState.NewLine, Transitions.Next(FlightState.Align, FlightSignal.LineUsedUp), "after the way back");
        Assert.Equal(FlightState.NewLine, Transitions.Next(FlightState.SavePointAlign, FlightSignal.LineUsedUp), "later trip");
        Assert.Equal(FlightState.DrillRemove, Transitions.Next(FlightState.NewLine, FlightSignal.Completed), "drill");
        Assert.Equal(FlightState.FindWayHome, Transitions.Next(FlightState.NewLine, FlightSignal.NoNewLine), "none");
        Assert.Equal(FlightState.FindWayHome, Transitions.Next(FlightState.NewLine, FlightSignal.Recall), "dock");
        Assert.True(Transitions.IsAtRock(FlightState.NewLine), "at rock: a saved flight goes back along the drilling");
    }
}
