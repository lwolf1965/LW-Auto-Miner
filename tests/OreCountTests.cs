using System;
using System.Collections.Generic;
using System.Linq;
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

    public static void ATripShowsWhatItAddedPerItemWithItsShare()
    {
        Dictionary<string, double> before = new() { ["Ice"] = 100 };
        Dictionary<string, double> after = new() { ["Ice"] = 400, ["Gold"] = 100 };
        Assert.Equal("Ice 300 (75%), Gold 100 (25%)", TripItems.GainedItems(before, after));
        Assert.Equal("none", TripItems.GainedItems(new Dictionary<string, double>(), new Dictionary<string, double>()));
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
        Assert.Equal("580.0|382.8|94.0",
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

    public static void ANextTripTakesTheBiggestMarkerOfTheOreAndSkipsLeftovers()
    {
        OrePoint[] free =
        {
            new(Marker("IronOre", 90, 40), 0), new(Marker("IronOre", 10, 8), 0), new(Marker("IronOre", 20, 0), 0),
            new(Marker("IceOre", 1, 40), 0), new(Marker("IronOre", 50, 30), 0),
        };
        List<double> counted = new();
        OreAmount Count(OreTarget target)
        {
            counted.Add(target.Position.X);
            return Size(target);
        }
        OreAmount Size(OreTarget target) => target.BoxSize.X switch
        {
            0 => new OreAmount(OreAmountState.Empty), 8 => Counted(19), 30 => Counted(300), _ => Counted(900),
        };

        OrePoint next = OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, Size, Count, 20);
        Assert.Equal(90.0, next.Target.Position.X, "the biggest, though not the nearest");
        Assert.Equal(Counted(900), next.Amount);
        Assert.Equal("90", string.Join("|", counted), "known amounts order them, only the winner is counted again");
        Assert.Equal(50.0, OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, t => Counted(300), Size, 20).Target.Position.X,
            "equal amounts: the nearest first, but those the new count shows as leftovers are skipped");
        Assert.True(OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, Size, Count, 901) == null, "leftovers only");
        Assert.True(OrePoints.NextTrip(free, "GoldOre", Vector3D.Zero, Size, Count, 20) == null, "no such ore");
        // The winner has shrunk to a leftover since its count: the next best one is counted.
        counted.Clear();
        OrePoint after = OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, Size,
            t => { counted.Add(t.Position.X); return t.Position.X == 90 ? Counted(5) : Size(t); }, 20);
        Assert.Equal(50.0, after.Target.Position.X);
        Assert.Equal("90|50", string.Join("|", counted));
    }

    public static void ANextTripPrefersACountedMarkerToOneThatCannotBeRead()
    {
        OrePoint[] free = { new(Marker("IronOre", 10, 40), 0), new(Marker("IronOre", 50, 30), 0) };
        OreAmount Read(OreTarget t) => t.Position.X < 20 ? new OreAmount(OreAmountState.Unread) : Counted(30);
        OrePoint next = OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, Read, Read, 20);
        Assert.Equal(50.0, next.Target.Position.X);
    }

    public static void TheListIsGroupedByOreAndTheBestTripComesFirst()
    {
        OrePoint At(string ore, double distance, OreAmount amount) =>
            new OrePoint(Marker(ore, distance, 40), distance) { Amount = amount };
        // Iron 94 kg per cell: 1000 cells = 94 t.
        OrePoint far = At("IronOre", 4000, Counted(1000)), near = At("IronOre", 500, Counted(200));
        OrePoint unknown = At("IronOre", 100, new OreAmount(OreAmountState.Waiting)), big = At("IronOre", 900, Counted(2000));
        OrePoint gold = At("GoldOre", 50, Counted(100));
        List<OrePoint> sorted = OrePoints.ByEfficiency(new[] { far, unknown, near, gold, big }, null);
        Assert.True(sorted.SequenceEqual(new[] { gold, big, near, far, unknown }),
            string.Join("|", sorted.Select(p => $"{p.Target.Ore}{p.Distance}")));
        // A miner that carries 20 t: a big deposit is no better than a 50 t one, so the nearer wins.
        List<OrePoint> capped = OrePoints.ByEfficiency(new[] { far, near, big }, 20_000);
        Assert.True(capped.SequenceEqual(new[] { near, big, far }), "cargo limit caps the tonnes");
        Assert.True(OrePoints.ByEfficiency(new[] { far, big }, 0).SequenceEqual(new[] { big, far }), "limit 0: unknown");
    }

    public static void MagnesiumAndGoldHaveTheirOwnKilogramsPerCell()
    {
        Assert.Near(6.62, Counted(100).Tonnes("MagnesiumOre"));
        Assert.Near(19.89, Counted(100).Tonnes("GoldOre"));
        Assert.Equal(5.6, Counted(100).Tonnes("CobaltOre"));
        Assert.Near(10.45, Counted(100).Tonnes("IceOre"));
        Assert.Near(5.74, Counted(100).Tonnes("NickelOre"));
        Assert.Equal(9.4, Counted(100).Tonnes("IronOre"));
        Assert.Near(6.52, Counted(100).Tonnes("Silicon"));
        Assert.Equal(71.9, Counted(100).Tonnes("LeadOre"));
        Assert.Equal(3.7, Counted(100).Tonnes("ChromiumOre"));
        Assert.Equal(6.5, Counted(100).Tonnes("CopperOre"), "not measured: the default");
    }

    public static void ANextTripKeepsAMarkerThatCannotBeRead()
    {
        OrePoint[] free = { new(Marker("IronOre", 10, 40), 0), new(Marker("IronOre", 50, 40), 0) };
        OrePoint next = OrePoints.NextTrip(free, "IronOre", Vector3D.Zero, _ => new OreAmount(OreAmountState.Unread),
            _ => new OreAmount(OreAmountState.Unread), 500);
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
        Assert.Equal("IronOre · 10 m · … t|IronOre · 20 m · ? t|NickelOre · 358 m · ~380 t",
            $"{items[0].Text}|{items[1].Text}|{items[2].Text}");
    }
}
