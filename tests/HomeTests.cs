using System;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class HomeTests
{
    private static Quaternion About(float x, float y, float z, double degrees) =>
        Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(x, y, z)), (float)(degrees * Math.PI / 180));

    private static void Near(Vector3D expected, Vector3D actual, string what) =>
        Assert.Near(0, (expected - actual).Length(), what);

    private static readonly Pose Mother = new(new Vector3D(1000, -200, 50), About(1, 2, 3, 40));
    private static readonly Pose Miner = new(new Vector3D(1012, -195, 48), About(-3, 1, 1, 130));
    private static readonly Vector3 PivotInShip = new(0.5f, -1.25f, 3);
    private static readonly Vector3 Out = new(0, 0, -1);
    private static readonly Vector3 BoxInShip = new(0.2f, 0.4f, -0.6f);

    private static DockPose Captured() =>
        DockPose.Capture(Mother, Miner, Miner.ToWorld(PivotInShip), Out, BoxInShip);

    public static void TheDockedPlaceIsWhereTheMinerWas()
    {
        DockedPlace place = Captured().Place(Mother);
        Near(Miner.Position, place.Position, "position");
        Near(Miner.ToWorld(PivotInShip), place.Pivot, "connector");
        Assert.Near(0, Attitude.Error(Miner.Orientation, place.Orientation).Radians, "rotation");
        Near(Vector3D.Zero + (Vector3D)Vector3.Transform(Out, Miner.Orientation), (Vector3D)place.Outward, "outward");
    }

    public static void TheDockedPlaceMovesAndTurnsWithTheMother()
    {
        Quaternion turn = About(0, 1, 0, 25);
        Pose moved = new(Mother.Position + new Vector3D(3, -7, 11), Quaternion.Normalize(turn * Mother.Orientation));
        DockedPlace place = Captured().Place(moved);
        // The same rigid move, applied to the docked miner.
        Vector3D Moved(Vector3D p) => moved.Position + (Vector3D)Vector3.Transform((Vector3)(p - Mother.Position), turn);
        Near(Moved(Miner.Position), place.Position, "position");
        Near(Moved(Miner.ToWorld(PivotInShip)), place.Pivot, "connector");
        Near(Moved(Miner.ToWorld(BoxInShip)) + (Vector3D)(place.Outward * 20), Captured().BoxCentreOut(moved, 20), "home point");
    }

    public static void TheWayAcrossTheDockLineHasNoPartAlongIt()
    {
        DockedPlace place = Captured().Place(Mother);
        (Vector3 a, Vector3 _) = ShipAxes.SideAxes(Out);
        Vector3 side = Vector3.Transform(a, place.Orientation);
        Vector3D pivot = place.Pivot + (Vector3D)(place.Outward * 20 + side * 1.5f);
        Vector3 across = DockPose.Across(pivot, place);
        Assert.Near(1.5, across.Length(), "size");
        Assert.Near(-1.5, Vector3.Dot(across, side), "back towards the line");
        Assert.Near(0, Vector3.Dot(across, place.Outward), "nothing along");
    }

    /// <summary>The way home needs turns of any size; the old rule read too small beyond a quarter turn.</summary>
    public static void TheAttitudeErrorWorksUpToAHalfTurn()
    {
        foreach (double degrees in new[] { 1.0, 89, 91, 135, 175, 179.5, 180, 200, 300 })
        {
            Quaternion from = About(2, -1, 4, 70);
            Quaternion wanted = Quaternion.Normalize(About(1, 1, -2, degrees) * from);
            (Vector3 axis, double radians) = Attitude.Error(from, wanted);
            double shortest = degrees > 180 ? 360 - degrees : degrees;
            Assert.Near(shortest, radians * 180 / Math.PI, $"angle for {degrees}");
            Quaternion after = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, (float)radians) * from);
            Assert.True(Attitude.Error(after, wanted).Radians < 0.002, $"arrives for {degrees}");
        }
    }

    public static void MinedItemsAreOreAndStone()
    {
        Assert.True(MinedRules.IsMined(true, "x : Vanilla\\Items\\Anything\\Thing.def"), "the game's ore flag");
        Assert.True(MinedRules.IsMined(false, "x : Vanilla\\Items\\Ores\\IronOre\\IronOre_Item.def"), "ore folder");
        Assert.True(MinedRules.IsMined(false, "x : Vanilla\\Items\\Raw\\IceOreItem.def"), "ice");
        Assert.True(MinedRules.IsMined(false, "x : Vanilla\\Items\\Raw\\Stone_Item.def"), "stone");
        Assert.False(MinedRules.IsMined(false, "x : Vanilla\\Items\\Components\\SteelPlate\\SteelPlate.def"), "a part");
        Assert.False(MinedRules.IsMined(false, null), "unknown");
    }

    public static void AHomeNameIsKnownAfterItIsKept()
    {
        Assert.True(!HomeIds.IsKnownName("Grid[Nobody]"), "not kept yet");
        HomeIds.KnowName("Grid[Big Dady]");
        HomeIds.KnowName(null);
        Assert.True(HomeIds.IsKnownName("Grid[Big Dady]"), "kept");
        Assert.True(!HomeIds.IsKnownName(null), "null");
    }
}
