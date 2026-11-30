using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class CellBoxTests
{
    public static void CellsThatArePartlyInsideCount()
    {
        CellBox box = CellBox.Covering(new Vector3D(-1.2, 0.5, 2), new Vector3D(1.2, 0.5, 3.01));
        Assert.Equal(new Vector3I(-2, 0, 2), box.Min, "low corner");
        Assert.Equal(new Vector3I(2, 1, 4), box.Max, "high corner");
        Assert.Equal(5L * 2 * 3, box.Count, "cells");
    }

    public static void TheBoxAroundAWayDoesNotCareAboutItsDirection()
    {
        Vector3D a = new(10.5, -3.5, 0), b = new(0.5, 3.5, 0);
        CellBox box = CellBox.Around(a, b, 1);
        Assert.Equal(new Vector3I(-1, -5, -1), box.Min, "low corner");
        Assert.Equal(new Vector3I(12, 5, 1), box.Max, "high corner");
        Assert.Equal(box, CellBox.Around(b, a, 1), "the other way round");
    }

    public static void TheBoxAroundPointsHoldsAllOfThem()
    {
        CellBox box = CellBox.Covering([new Vector3D(1, 8, -2), new Vector3D(-4, 2, 0.5), new Vector3D(0, 0, 0)]);
        Assert.Equal(new Vector3I(-4, 0, -2), box.Min, "low corner");
        Assert.Equal(new Vector3I(1, 8, 1), box.Max, "high corner");
    }

    public static void ACountOfABigBoxDoesNotOverflow()
    {
        CellBox box = CellBox.Covering(new Vector3D(0, 0, 0), new Vector3D(1999, 1999, 1999));
        Assert.Equal(8_000_000_000L, box.Count, "cells");
    }
}
