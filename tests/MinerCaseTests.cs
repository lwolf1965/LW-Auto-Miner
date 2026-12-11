using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class MinerCaseTests
{
    private static StopSpot Stop(StopReason reason, double x) =>
        new(reason, FlightState.FindWayHome, new Vector3D(x, 0, 0));

    public static void ThreeTriesAreAllowedAndTheFourthIsNot()
    {
        MinerCase miner = new();
        Assert.True(miner.CountTry());
        Assert.True(miner.CountTry());
        Assert.True(miner.CountTry());
        Assert.False(miner.CountTry(), "the fourth waits for the pilot");
    }

    public static void APilotStartsTheTriesAgain()
    {
        MinerCase miner = new();
        for (int i = 0; i < 4; i++) miner.CountTry();
        miner.GoesHome = true;
        miner.Result = new LastResult("Stopped", StatusTone.Problem, true);
        miner.StoppedAgain(Stop(StopReason.OffLine, 0));
        miner.PilotChanged();
        Assert.Equal(0, miner.Tries);
        Assert.False(miner.GoesHome);
        Assert.True(miner.Result == null, "the old result is gone");
        Assert.True(miner.LastStop == null, "the old stop is gone");
        Assert.True(miner.CountTry(), "a pilot who left gives a fresh try");
    }

    public static void TheSameStopAtTheSameSpotCallsThePilot()
    {
        MinerCase miner = new();
        Assert.False(miner.StoppedAgain(Stop(StopReason.OffLine, 0)), "the first time: a try is made");
        Assert.False(miner.WaitsForPilot);
        Assert.True(miner.StoppedAgain(Stop(StopReason.OffLine, 0.5)), "the second time, half a metre away");
        Assert.True(miner.WaitsForPilot);
    }

    public static void AnotherSpotOrAnotherReasonIsAnotherStop()
    {
        MinerCase miner = new();
        miner.StoppedAgain(Stop(StopReason.OffLine, 0));
        Assert.False(miner.StoppedAgain(Stop(StopReason.OffLine, 5)), "5 m away: it got further");
        Assert.False(miner.StoppedAgain(Stop(StopReason.Rotated, 5)), "another reason");
        Assert.True(miner.StoppedAgain(Stop(StopReason.Rotated, 5)), "now the same twice");
    }

    public static void AStopWithoutAPlaceIsNeverTheSame()
    {
        MinerCase miner = new();
        StopSpot unknown = new(StopReason.OffLine, FlightState.FlyHome, null);
        miner.StoppedAgain(unknown);
        Assert.False(miner.StoppedAgain(unknown));
    }

    public static void DockingClearsWhatWasHeldButNotTheResult()
    {
        MinerCase miner = new();
        miner.GoesHome = true;
        miner.CountTry();
        miner.StoppedAgain(Stop(StopReason.OffLine, 0));
        miner.Result = new LastResult("Stopped", StatusTone.Problem, false);
        miner.Docked();
        Assert.False(miner.GoesHome);
        Assert.Equal(0, miner.Tries);
        Assert.True(miner.LastStop == null);
        Assert.True(miner.Result != null, "shown once more");
    }

    public static void ARecordIsNotedOncePerKind()
    {
        MinerCase miner = new();
        Assert.True(miner.NoteSaved(true));
        Assert.False(miner.NoteSaved(true));
        Assert.True(miner.NoteSaved(false), "the other kind is a new line");
        Assert.False(miner.NoteSaved(false));
    }

    public static void CasesAreKeptPerMiner()
    {
        MinerCases cases = new();
        Assert.True(cases.Find("[M1]#1") == null);
        cases.Of("[M1]#1").GoesHome = true;
        Assert.True(cases.AnyGoesHome);
        Assert.False(cases.Of("[M2]#2").GoesHome, "each miner on its own");
        Assert.Equal(2, cases.All().Count);
        cases.Clear();
        Assert.False(cases.AnyGoesHome);
        Assert.True(cases.Find("[M1]#1") == null);
    }

    public static void APilotClearsTheWishToGoOnMining()
    {
        MinerCase held = new() { PilotHome = true, Continues = 2 };
        held.PilotChanged();
        Assert.False(held.PilotHome, "after the pilot");
        held.PilotHome = true;
        held.Docked();
        Assert.False(held.PilotHome, "after the dock");
        Assert.True(MinerCase.MaxContinues > 0, "a limit");
    }

}
