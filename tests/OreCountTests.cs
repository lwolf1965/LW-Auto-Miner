using System;
using System.Collections.Generic;
using ClientPlugin.Flight;
using ClientPlugin.Ui;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>Which markers are counted when, what a count says, and what the dropdown shows of it.</summary>
public static class OreCountTests
{
    private static OreTarget Marker(string ore, double x, double size) =>
        new(new OreName(ore, ore), new Vector3D(x, 0, 0), new Vector3D(size, size, size), "detector");

    private static OreAmount Counted(int cells) => new(OreAmountState.Counted, cells);

    private static string Take(OreCountQueue queue) =>
        queue.TryTake(out string tag, out OreTarget target) ? $"{tag} {target.Ore}" : "nothing";

    public static void AMarkerIsQueuedOnceAndKeepsItsAmount()
    {
        OreCountQueue queue = new();
        Assert.Equal(OreAmountState.Waiting, queue.Offer("M1", Marker("IronOre", 0, 40), 0).State);
        queue.Offer("M3", Marker("IronOre", OreCountQueue.SamePlace, 40), 0);
        Assert.Equal(1, queue.Waiting);
        Assert.Equal("M3 IronOre", Take(queue), "the row seen last");

        queue.Offer("M3", Marker("IronOre", 0, 40), 100);
        Assert.Equal(0, queue.Waiting, "being counted");
        queue.Done(Marker("IronOre", 0, 40), Counted(500), 100);
        Assert.Equal(Counted(500), queue.Offer("M3", Marker("IronOre", 0, 40), 101));
        Assert.Equal(0, queue.Waiting);
    }

    public static void AnotherOrePlaceOrBoxIsAnotherMarker()
    {
        OreCountQueue queue = new();
        queue.Offer("M1", Marker("IronOre", 0, 40), 0);
        queue.Offer("M1", Marker("NickelOre", 0, 40), 0);
        queue.Offer("M1", Marker("IronOre", OreCountQueue.SamePlace + 1, 40), 0);
        queue.Offer("M1", Marker("IronOre", 0, 40 + OreCountQueue.SameSize + 1), 0);
        Assert.Equal(4, queue.Waiting);
    }

    public static void AnOldCountIsDoneAgainAfterNewMarkers()
    {
        OreCountQueue queue = new();
        queue.Offer("M1", Marker("IronOre", 0, 40), 0);
        Take(queue);
        queue.Done(Marker("IronOre", 0, 40), Counted(500), 0);

        queue.Offer("M1", Marker("IronOre", 0, 40), OreCountQueue.RecountSeconds - 1);
        Assert.Equal(0, queue.Waiting, "still new enough");
        OreAmount shown = queue.Offer("M1", Marker("IronOre", 0, 40), OreCountQueue.RecountSeconds);
        Assert.Equal(Counted(500), shown, "the old amount stays until the new one");
        queue.Offer("M1", Marker("IceOre", 50, 40), OreCountQueue.RecountSeconds);
        Assert.Equal("M1 IceOre", Take(queue));
        Assert.Equal("M1 IronOre", Take(queue));
        Assert.Equal("nothing", Take(queue));
    }

    public static void AForgottenMarkerAndAClearedQueueStartAgain()
    {
        OreCountQueue queue = new();
        queue.Offer("M1", Marker("IronOre", 0, 40), 0);
        Take(queue);
        queue.Forget(Marker("IronOre", 0, 40));
        queue.Offer("M1", Marker("IronOre", 0, 40), 1);
        Assert.Equal(1, queue.Waiting);
        queue.Clear();
        Assert.Equal(0, queue.Waiting);
    }

    public static void WhatACountSays()
    {
        OreTarget marker = Marker("IronOre", 0, 40);
        Assert.Equal(Counted(9), OreAmount.Of(marker, 9, 0));
        Assert.Equal(OreAmountState.Unread, OreAmount.Of(marker, 0, 0).State, "a box with a size and no ore found");
        Assert.Equal(OreAmountState.Unread, OreAmount.Of(marker, 900, 1).State, "a body left out");
        Assert.Equal(OreAmountState.Empty, OreAmount.Of(Marker("IronOre", 0, 0), 0, 0).State);
    }

    public static void TonnageUsesTheMeasuredCellMass()
    {
        Assert.Equal("1677.5|780.3|188.0",
            FormattableString.Invariant($"{Counted(8923).Tonnes("CopperOre"):0.0}|{Counted(6669).Tonnes("NickelOre"):0.0}|") +
            FormattableString.Invariant($"{Counted(1000).Tonnes("IronOre"):0.0}"));
    }

    public static void OnlyKnownSmallOrEmptyMarkersAreHidden()
    {
        Assert.True(Counted(19).Hidden(20), "under the minimum");
        Assert.False(Counted(20).Hidden(20));
        Assert.True(new OreAmount(OreAmountState.Empty).Hidden(1));
        Assert.False(new OreAmount(OreAmountState.Waiting).Hidden(500));
        Assert.False(new OreAmount(OreAmountState.Unread).Hidden(500));
    }

    public static void ANextTripSkipsLeftoversAndCountsOnlyUntilOneWillDo()
    {
        OrePoint[] free =
        {
            new(Marker("IronOre", 90, 40), 0), new(Marker("IronOre", 10, 8), 0), new(Marker("IronOre", 20, 0), 0),
            new(Marker("IceOre", 1, 40), 0), new(Marker("IronOre", 50, 40), 0),
        };
        List<double> counted = new();
        OreAmount Count(OreTarget target)
        {
            counted.Add(target.Position.X);
            return target.BoxSize.X switch { 0 => new OreAmount(OreAmountState.Empty), 8 => Counted(19), _ => Counted(20) };
        }

        OrePoint next = OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, Count, 20);
        Assert.Equal(50.0, next.Target.Position.X);
        Assert.Equal(Counted(20), next.Amount);
        Assert.Equal("10|20|50", string.Join("|", counted), "nearest first, the same ore, no further than needed");
        Assert.True(OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, Count, 21) == null, "leftovers only");
        Assert.True(OrePoints.NextTrip(free, "GoldOre", Vector3D.Zero, Count, 20) == null, "no such ore");
    }

    public static void ANextTripKeepsAMarkerThatCannotBeRead()
    {
        OrePoint[] free = { new(Marker("IronOre", 10, 40), 0), new(Marker("IronOre", 50, 40), 0) };
        OrePoint next = OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, _ => new OreAmount(OreAmountState.Unread), 500);
        Assert.Equal(10.0, next.Target.Position.X);
    }

    public static void TheDropdownRowShowsTheAmount()
    {
        OrePoint[] points =
        {
            new(Marker("IronOre", 0, 40), 10),
            new OrePoint(Marker("IronOre", 100, 40), 20) { Amount = new OreAmount(OreAmountState.Unread) },
            new OrePoint(Marker("NickelOre", 200, 40), 358) { Amount = Counted(6669) },
        };
        (IReadOnlyList<OreItem> items, _) = OreChoice.For(points, null, null);
        Assert.Equal("IronOre · 10 m · … t · miner|IronOre · 20 m · ? t · miner|NickelOre · 358 m · ~780 t · miner",
            $"{items[0].Text}|{items[1].Text}|{items[2].Text}");
    }
}
