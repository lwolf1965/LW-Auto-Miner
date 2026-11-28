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

    public static void DoneAndThePlayersStopSwitchTheLightOff()
    {
        foreach (var reason in new[] { StopReason.None, StopReason.Emergency, StopReason.StopButton })
            Assert.Equal(StatusLights.Off, StatusLights.ForEnd(reason), reason.ToString());
    }

    public static void TheDialogColoursOnlyWaitingAndFailed()
    {
        Assert.Equal(StatusTone.Waiting, StatusLights.ToneOf(StatusLights.Waiting));
        Assert.Equal(StatusTone.Failed, StatusLights.ToneOf(StatusLights.Failed));
        foreach (var look in new[] { StatusLights.Travel, StatusLights.Remove, StatusLights.Collect, StatusLights.Off, null })
            Assert.Equal(StatusTone.Normal, StatusLights.ToneOf(look));
    }

    public static void AMinerThatCannotGoOnShowsRed()
    {
        foreach (var reason in new[] { StopReason.Stuck, StopReason.BackOutBlocked, StopReason.Obstacle, StopReason.NoThrust,
                     StopReason.OffLine, StopReason.TimeLimit, StopReason.Error })
            Assert.Equal(StatusLights.Failed, StatusLights.ForEnd(reason), reason.ToString());
    }

    public static void RedIsOnlyForFailedAndCollectIsGreen()
    {
        foreach (var look in new[] { StatusLights.Travel, StatusLights.Approach, StatusLights.Remove, StatusLights.Collect,
                     StatusLights.Circle, StatusLights.BackOff, StatusLights.Return })
            Assert.False(look.Red == 255 && look.Green == 0 && look.Blue == 0, look.Name);
        Assert.Equal("green", StatusLights.Collect.Name);
        Assert.False(StatusLights.Off.On);
    }
}
