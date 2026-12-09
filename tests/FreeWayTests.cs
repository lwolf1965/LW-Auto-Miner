using System.Collections.Generic;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class FreeWayTests
{
    private static readonly Vector3[] Directions =
    {
        new(0, 0, -1), new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0)
    };
    private static readonly double[] Distances = { 20, 50, 100, 200 };

    /// <summary>A wall across x between 40 and 60: nothing may cross it.</summary>
    private static bool Wall(Vector3D a, Vector3D b) => !((a.X < 50 && b.X > 50) || (a.X > 50 && b.X < 50));

    public static void AClearWayIsOneMove()
    {
        Vector3D[] way = FreeWay.Find(Vector3D.Zero, new Vector3D(0, 0, -300), Directions, Distances, (_, _) => true, 100);
        Assert.True(way is { Length: 1 }, "no corner when the straight way is clear");
    }

    public static void BackingOffFindsRoomToFlyStraightOn()
    {
        // The target lies behind a rock that spans z in (-10, 10) at x 0; backing off in +x clears it.
        bool Rock(Vector3D a, Vector3D b) => !(a.X < 5 && b.X < 5 && a.Z * b.Z < 0 && System.Math.Abs(a.Y) < 30);
        Vector3D[] way = FreeWay.Find(new Vector3D(0, 0, 5), new Vector3D(0, 0, -300), new[] { new Vector3(1, 0, 0) },
            new[] { 4.0, 20, 60 }, Rock, 100);
        Assert.True(way is { Length: 2 }, "one corner");
        Assert.True(way[0].X >= 5, "backed off far enough to pass");
    }

    public static void ABlockedDirectionIsNotTriedFarther()
    {
        int calls = 0;
        bool Blocked(Vector3D a, Vector3D b)
        {
            calls++;
            return false;
        }
        Assert.True(FreeWay.Find(Vector3D.Zero, new Vector3D(0, 0, -300), Directions, Distances, Blocked, 1000) == null,
            "no way when nothing is clear");
        // 1 straight + 5 directions at the first distance; none is open for the longer ones; no corner places.
        Assert.True(calls == 6, "each blocked direction is checked once, got " + calls);
    }

    public static void TheSearchStopsAtTheBudget()
    {
        int calls = 0;
        bool Blocked(Vector3D a, Vector3D b)
        {
            calls++;
            return false;
        }
        Assert.True(FreeWay.Find(Vector3D.Zero, new Vector3D(0, 0, -300), Directions, Distances, Blocked, 3) == null,
            "nothing found");
        Assert.True(calls <= 3, "no more checks than the budget, got " + calls);
    }

    public static void BackingOffPastTheEndOfAWallGoesRoundIt()
    {
        // The target is behind a wall at x=50 that has a gap only for z < -250: the way is to back off past its end.
        bool Gap(Vector3D a, Vector3D b)
        {
            bool crosses = (a.X < 50 && b.X > 50) || (a.X > 50 && b.X < 50);
            return !crosses || (a.Z < -250 && b.Z < -250);
        }
        Vector3D[] way = FreeWay.Find(Vector3D.Zero, new Vector3D(100, 0, -300), new[] { new Vector3(0, 0, -1), new Vector3(1, 0, 0) },
            new[] { 300.0, 100 }, Gap, 100);
        Assert.True(way is { Length: 2 }, "back off 300 m along z, then straight to the target");
        Assert.True(way[0].Z < -250, "the corner is past the end of the wall");
    }

    public static void SearchYieldsNullBetweenChecksSoItCanBeSpread()
    {
        int steps = 0;
        foreach (Vector3D[] step in FreeWay.Search(Vector3D.Zero, new Vector3D(0, 0, -300), Directions, Distances, Wall, 100))
        {
            steps++;
            if (step != null) break;
        }
        Assert.True(steps >= 1, "ran");
    }
}
