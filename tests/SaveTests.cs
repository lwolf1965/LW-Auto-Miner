using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class SaveTests
{
    internal static SavedFlight Make(FlightState state, double x = 0, string tag = "[M1]", bool drill = false) => new()
    {
        MinerTag = tag, MinerName = "Miner [M1]", MotherName = "[I a Mama]", SavedAt = new DateTime(2026, 11, 28, 19, 0, 0),
        Why = "world save", State = state, Trip = 2, CargoFull = true,
        Ship = new SavedPose(new SavedVector(1000000.125 + x, -250.5, 3.25), new SavedRotation(0, 0, 0, 1)),
        Dock = new SavedDock(new SavedVector(1, 2, 3), new SavedRotation(0, 0, 0, 1), new SavedVector(0, 1, 0),
            new SavedVector(0, 1, 0), new SavedVector(0, 0, 0), "up", new SavedVector(0, 0, 1), "backward", new SavedVector(84, 34, 8)),
        Target = new SavedTarget("IronOre", "Iron", new SavedVector(10, 20, 30), new SavedVector(4, 5, 6), "mother"),
        Drill = drill
            ? new SavedDrill(1, 12, 9.87, 2.13, new SavedPose(new SavedVector(1, 1, 1), new SavedRotation(0, 0, 0, 1)),
                new SavedVector(0, 0, 1), 3.5, new SavedVector(0.1, 0, 0),
                new SavedCollectEntry(1.5, new SavedVector(0, 0.2, 0)), null)
            : null
    };

    private static Pose At(double x) => new(new Vector3D(1000000.125 + x, -250.5, 3.25), new Quaternion(0, 0, 0, 1));

    public static void ALevelFlightIsStillOneAfterALoad()
    {
        SavedFlight written = Make(FlightState.FlyHome) with { Level = true };
        Assert.True(SaveFormat.TryRead(SaveFormat.Write(new[] { written }),
            out List<SavedFlight> read, out string problem), problem ?? "");
        Assert.True(read[0].Level, "level");
    }

    public static void ARecordComesBackAsItWasWritten()
    {
        SavedFlight written = Make(FlightState.DrillCollect, drill: true);
        Assert.True(SaveFormat.TryRead(SaveFormat.Write(new[] { written }),
            out List<SavedFlight> read, out string problem), problem ?? "");
        Assert.Equal(1, read.Count);
        Assert.True(written == read[0], "every field survives");
    }

    /// <summary>A file written by 0.1.1.0 has the state TunnelEntry: it must still be read, as TunnelFlight.</summary>
    public static void AnOldTunnelEntryRecordReadsAsTunnelFlight()
    {
        string text = SaveFormat.Write(new[] { Make(FlightState.TunnelFlight, drill: true) })
            .Replace("\"TunnelFlight\"", "\"TunnelEntry\"");
        Assert.True(text.Contains("\"TunnelEntry\""), "the old name is in the file");
        Assert.True(SaveFormat.TryRead(text, out List<SavedFlight> read, out string problem), problem ?? "");
        Assert.Equal(FlightState.TunnelFlight, read.Single().State);
    }

    public static void StatesAreSavedByName() =>
        Assert.True(SaveFormat.Write(new[] { Make(FlightState.FlyHome) }).Contains("\"FlyHome\""), "state name in the file");

    public static void UnknownFieldsAreIgnoredAndMissingOnesAreDefaults()
    {
        string text = SaveFormat.Write(new[] { Make(FlightState.FlyHome) })
            .Replace("\"Trip\": 2,", "\"SomethingNew\": { \"a\": 1 },");
        Assert.True(SaveFormat.TryRead(text, out List<SavedFlight> read, out string problem), problem ?? "");
        Assert.Equal(0, read.Single().Trip);
    }

    public static void ANewerOrBrokenFileIsNotUsed()
    {
        string newer = SaveFormat.Write(new[] { Make(FlightState.FlyHome) }).Replace("\"Version\": 2", "\"Version\": 3");
        Assert.False(SaveFormat.TryRead(newer, out List<SavedFlight> read, out _), "newer");
        Assert.Equal(0, read.Count);
        Assert.False(SaveFormat.TryRead("{ half", out _, out _), "broken");
    }

    /// <summary>Its places are measured at the grid origin: they would send the ship to a wrong place.</summary>
    public static void ARecordWithoutAShipPointIsLeftOut()
    {
        SavedFlight old = Make(FlightState.FlyHome);
        string text = SaveFormat.Write(new[] { old with { Dock = old.Dock with { ShipPoint = null } } })
            .Replace("\"Version\": 2", "\"Version\": 1");
        Assert.True(SaveFormat.TryRead(text, out List<SavedFlight> read, out string problem), problem ?? "");
        Assert.Equal(0, read.Count);
    }

    public static void ARecordWithoutWhatAReturnNeedsIsLeftOut()
    {
        string text = SaveFormat.Write(new[] { Make(FlightState.FlyHome) with { Dock = null }, Make(FlightState.Turn) });
        Assert.True(SaveFormat.TryRead(text, out List<SavedFlight> read, out _), "readable");
        Assert.Equal(FlightState.Turn, read.Single().State);
    }

    public static void MinersWithOneTagAtTwoHomesKeepTheirOwnRecords()
    {
        List<SavedFlight> list = new() { Make(FlightState.Turn) with { MotherName = "[Big Dady] base" } };
        for (int i = 0; i < SaveFormat.KeptPerMiner + 5; i++) list = SaveFormat.Add(list, Make(FlightState.Turn, x: i));
        Assert.Equal(1, list.Count(f => f.MotherName == "[Big Dady] base"));
        Assert.Equal(SaveFormat.KeptPerMiner + 1, list.Count);
    }

    public static void LiveRecordsKeepOnlyTheNewestOfEachMiner()
    {
        List<SavedFlight> list = new() { Make(FlightState.Turn, tag: "[M2]") };
        for (int i = 0; i < 50; i++) list = SaveFormat.AddLive(list, Make(FlightState.Turn, x: i), 40);
        Assert.Equal(40, list.Count(f => f.MinerTag == "[M1]"));
        Assert.Equal(1, list.Count(f => f.MinerTag == "[M2]"), "another miner keeps its own");
        Assert.True(list.Last(f => f.MinerTag == "[M1]") == Make(FlightState.Turn, x: 49), "newest stays");
    }

    public static void OnlyTheNewestRecordsOfAMinerAreKept()
    {
        List<SavedFlight> list = new() { Make(FlightState.Turn, tag: "[M2]") };
        for (int i = 0; i < SaveFormat.KeptPerMiner + 5; i++) list = SaveFormat.Add(list, Make(FlightState.Turn, x: i));
        Assert.Equal(SaveFormat.KeptPerMiner, list.Count(f => f.MinerTag == "[M1]"));
        Assert.Equal(1, list.Count(f => f.MinerTag == "[M2]"), "another miner keeps its own");
        Assert.True(list.Last(f => f.MinerTag == "[M1]") == Make(FlightState.Turn, x: SaveFormat.KeptPerMiner + 4), "newest stays");
    }

    public static void TheRecordWhereTheShipIsFits()
    {
        SavedFlight[] records = new[] { Make(FlightState.Approach, x: 0), Make(FlightState.DrillCollect, x: 50),
            Make(FlightState.FlyHome, x: 90) };
        SaveMatch match = ResumeRules.Best(records, "[M1]", "Miner [M1]", "[I a Mama]", At(50.4)).Value;
        Assert.Equal(FlightState.DrillCollect, match.Flight.State);
        Assert.True(match.Fits, "0.4 m off fits");
        Assert.False(ResumeRules.Best(records, "[M1]", "Miner [M1]", "[I a Mama]", At(70)).Value.Fits, "20 m off");
        Assert.True(ResumeRules.Best(records, "[M1]", "Other [M1]", "[I a Mama]", At(50)) == null, "another grid");
        Assert.True(ResumeRules.Best(records, "[M1]", "Miner [M1]", "Other", At(50)) == null, "another mother");
    }

    public static void OfEqualRecordsTheNewestIsTaken()
    {
        SavedFlight[] records = new[] { Make(FlightState.Approach), Make(FlightState.FindWayHome) };
        Assert.Equal(FlightState.FindWayHome,
            ResumeRules.Best(records, "[M1]", "Miner [M1]", "[I a Mama]", At(0)).Value.Flight.State);
    }

    public static void ATurnedShipDoesNotFit()
    {
        Pose turned = new(At(0).Position, Quaternion.CreateFromAxisAngle(new Vector3(0, 1, 0), (float)(Math.PI / 4)));
        Assert.False(ResumeRules.Best(new[] { Make(FlightState.Turn) }, "[M1]", "Miner [M1]", "[I a Mama]", turned).Value.Fits,
            "45 degrees off");
    }

    private static FlightState? First(SavedFlight flight, Vector3 toDock)
    {
        Vector3 outward = new(0, 1, 0);
        Vector3 across = toDock - outward * Vector3.Dot(toDock, outward);
        return ResumeRules.FirstState(flight, toDock, across, outward, out _);
    }

    public static void AtTheRockTheReturnStartsBackingOut()
    {
        Vector3 far = new(100, 50, 0);
        foreach (FlightState state in new[]
                 {
                     FlightState.DrillRemove, FlightState.DrillCollect, FlightState.GapTravel, FlightState.Stuck,
                     FlightState.BackOff, FlightState.NoseCircle, FlightState.ReturnToStart, FlightState.Align, FlightState.TunnelFlight
                 })
        {
            Assert.True(First(Make(state, drill: true), far) == FlightState.ReturnToStart, state.ToString());
            Assert.True(First(Make(state), far) == null, state + " without drill data");
        }
    }

    public static void InOpenSpaceTheReturnStartsWithFindWayHome()
    {
        foreach (FlightState state in new[]
                 { FlightState.Turn, FlightState.Approach, FlightState.SavePointAlign, FlightState.FindWayHome, FlightState.HomeTurn,
                     FlightState.FlyHome })
            Assert.True(First(Make(state), new Vector3(100, 0, 0)) == FlightState.FindWayHome, state.ToString());
    }

    public static void NearTheDockThereIsNoTurnOffTheDockLine()
    {
        // The dock is below: the way to it points against "outward".
        Assert.True(First(Make(FlightState.Dock), new Vector3(0.2f, -8, 0)) == FlightState.HomeAlign, "on the line");
        Assert.True(First(Make(FlightState.Depart), new Vector3(0, -20.5f, 0)) == FlightState.HomeAlign, "end of the way out");
        Assert.True(First(Make(FlightState.LineUp), new Vector3(5, -8, 0)) == null, "the mother ship moved a little");
        Assert.True(First(Make(FlightState.HomeAlign), new Vector3(60, -8, 0)) == FlightState.FindWayHome, "she is far");
        Assert.True(First(Make(FlightState.Dock), new Vector3(0, 8, 0)) == null, "behind the dock");
    }

    public static void ADockedOrFinishedRecordGivesNoReturn()
    {
        Assert.True(First(Make(FlightState.WaitUnload), new Vector3(0, -1, 0)) == null, "waiting");
        Assert.True(First(Make(FlightState.Done), new Vector3(0, -1, 0)) == null, "done");
    }

    public static void EveryStateOfTheReturnCanBeReachedFromItsFirstState()
    {
        // A restored flight follows the usual table from its first state to the dock.
        foreach (FlightState first in new[] { FlightState.ReturnToStart, FlightState.FindWayHome, FlightState.HomeAlign })
        {
            FlightState state = first;
            for (int i = 0; i < 10 && state != FlightState.WaitUnload; i++) state = Transitions.Next(state, FlightSignal.Completed);
            Assert.Equal(FlightState.WaitUnload, state);
        }
    }

    public static void AMinerInItsTunnelDrillsOnAfterALoad()
    {
        Assert.True(ResumeRules.ContinuesInTunnel(FlightState.DrillRemove), "remove");
        Assert.True(ResumeRules.ContinuesInTunnel(FlightState.DrillCollect), "collect");
        Assert.False(ResumeRules.ContinuesInTunnel(FlightState.Stuck), "an escape goes home");
        Assert.True(ResumeRules.TunnelProblem(0.009, 9.69, 13.7, 31.4, false) == null, "M1, 11 Dec: in the nose circle");
    }

    public static void AMinerFarFromItsLineGoesHomeAfterALoad()
    {
        Assert.True(ResumeRules.TunnelProblem(0.8, 2, 10, 30, false) != null, "off the line");
        Assert.True(ResumeRules.TunnelProblem(0.1, 25, 10, 30, false) != null, "turned");
        Assert.True(ResumeRules.TunnelProblem(0.1, 2, 40, 30, false) != null, "past the end");
        Assert.True(ResumeRules.TunnelProblem(0.1, 2, 10, 30, true) != null, "cargo full");
    }

}
