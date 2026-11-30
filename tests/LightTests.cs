using ClientPlugin.Flight;
using ClientPlugin.Probe;

namespace LwAutoMiner.Tests;

public static class LightTests
{
    public static void TheTagIsFoundInABlockName()
    {
        Assert.True(NameTags.IsStatusLight("Light 1 [AM STAT]"));
        Assert.True(NameTags.IsStatusLight("[am stat] beacon"));
        Assert.False(NameTags.IsStatusLight("Light [AM]"));
        Assert.False(NameTags.IsStatusLight("[Auto miner]"), "the LCD tag");
    }

    public static void APilotTakesOverWhenNoFlightRuns()
    {
        PilotWatch watch = new();
        Assert.Equal(PilotChange.None, watch.Update("[M1]", hasPilot: false, flying: false));
        Assert.Equal(PilotChange.Entered, watch.Update("[M1]", true, false));
        Assert.Equal(PilotChange.None, watch.Update("[M1]", true, false), "only once");
        Assert.Equal(PilotChange.Entered, watch.Update("[M2]", true, false), "each miner on its own");
        Assert.Equal(PilotChange.Left, watch.Update("[M1]", false, false));
        Assert.Equal(PilotChange.None, watch.Update("[M1]", true, true), "waiting to be unloaded: the flight goes on");
        Assert.Equal(PilotChange.Entered, watch.Update("[M1]", true, false), "the flight is over, the pilot still sits");
        Assert.Equal(PilotChange.None, watch.Update("[M1]", false, true), "a flight keeps its own light");
        watch.Forget();
        Assert.Equal(PilotChange.None, watch.Update("[M2]", false, false));
    }

    public static void OnlyDoneSwitchesTheLightOff() =>
        Assert.Equal(StatusLights.Off, StatusLights.ForEnd(StopReason.None));

    public static void TheDialogShowsWorkingWaitingAndProblem()
    {
        Assert.Equal(StatusTone.Waiting, StatusLights.ToneOf(StatusLights.Waiting));
        Assert.Equal(StatusTone.Problem, StatusLights.ToneOf(StatusLights.Failed));
        Assert.Equal(StatusTone.Normal, StatusLights.ToneOf(StatusLights.Off), "ended without a problem");
        foreach (StatusLight look in new[] { StatusLights.Travel, StatusLights.Approach, StatusLights.Remove, StatusLights.Collect,
                     StatusLights.Circle, StatusLights.BackOff, StatusLights.Return, null })
            Assert.Equal(StatusTone.Working, StatusLights.ToneOf(look), look?.Name ?? "no light");
    }

    public static void AMinerThatCannotGoOnShowsRed()
    {
        foreach (StopReason reason in new[] { StopReason.Emergency, StopReason.StopButton, StopReason.Stuck, StopReason.BackOutBlocked,
            StopReason.Obstacle, StopReason.NoThrust,
                     StopReason.OffLine, StopReason.TimeLimit, StopReason.Error })
            Assert.Equal(StatusLights.Failed, StatusLights.ForEnd(reason), reason.ToString());
    }

    public static void RedIsOnlyForFailedAndCollectIsGreen()
    {
        foreach (StatusLight look in new[] { StatusLights.Travel, StatusLights.Approach, StatusLights.Remove, StatusLights.Collect,
                     StatusLights.Circle, StatusLights.BackOff, StatusLights.Return })
            Assert.False(look.Red == 255 && look.Green == 0 && look.Blue == 0, look.Name);
        Assert.Equal("green", StatusLights.Collect.Name);
        Assert.False(StatusLights.Off.On);
    }
}
