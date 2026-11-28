using System;
using System.Linq;
using ClientPlugin.Flight;
using ClientPlugin.Localization;

namespace LwAutoMiner.Tests;

/// <summary>
/// The English on-screen texts, word for word as Lone approved them. A change here is a UI text change and needs his
/// agreement.
/// </summary>
public static class ScreenTextTests
{
    public static void FixedStatusTexts()
    {
        Assert.Equal("Ready", FlightText.Ready);
        Assert.Equal("Unload waiting", FlightText.UnloadWaiting);
        Assert.Equal("Undocking", FlightText.Undocking);
        Assert.Equal("Turning", FlightText.Turning);
        Assert.Equal("Braking", FlightText.Braking);
        Assert.Equal("Docking", FlightText.Docking);
        Assert.Equal("Done, docked", FlightText.Done);
        Assert.Equal("Find way home", FlightText.FindWayHome);
        Assert.Equal("Find way home: no signal", FlightText.FindWayHomeNoSignal);
        Assert.Equal("Find way home: mother moving", FlightText.FindWayHomeMotherMoving);
    }

    public static void UnloadWaitingShowsWhyTheNextTripCannotStart()
    {
        Assert.Equal("Unload waiting: someone in cockpit",
            FlightText.UnloadWaitingBecause(new StartRefusal(StartProblem.SomeoneInCockpit)));
        Assert.Equal("Unload waiting",
            FlightText.UnloadWaitingBecause(new StartRefusal(StartProblem.CargoOverMaximum)));
        Assert.Equal("No tagged miners found", UiTexts.Current.NoMiners);
    }

    public static void DoneShowsWhyNothingWasMined()
    {
        Assert.Equal("Done, docked", FlightText.DoneAfter(DoneReason.None));
        Assert.Equal("Done, docked: no rock at the marker", FlightText.DoneAfter(DoneReason.NoRockAtMarker));
        Assert.Equal("Done, docked: no ore detected", FlightText.DoneAfter(DoneReason.NoOre));
        Assert.Equal("Stopped: stop button", FlightText.Stopped(StopReason.StopButton));
    }

    public static void EveryStartRefusalText()
    {
        var expected = new[]
        {
            "Not ready: only [M1] in test 1", "Not ready: two grids tagged [M1]", "Not ready: no mother ship tag",
            "Not ready: more than one mother ship", "Not ready: more than one connector locked",
            "Not ready: not docked on mother ship", "Not ready: someone in cockpit",
            "Not ready: mouse-aim steering active", "Not ready: no flight controls", "Not ready: no working gyroscope",
            "Not ready: connector direction unclear", "Not ready: no thrust along the path", "?",
            "Not ready: drill direction unclear", "Not ready: no ore detected", "Unload waiting"
        };
        var problems = Enum.GetValues<StartProblem>();
        Assert.Equal(expected.Length, problems.Length);
        foreach (var problem in problems.Where(p => p != StartProblem.MissingThrust))
            Assert.Equal(expected[(int)problem], FlightText.Refused(new StartRefusal(problem)));
        var missing = Enum.GetValues<ShipDirection>()
            .Select(d => FlightText.Refused(new StartRefusal(StartProblem.MissingThrust, d)));
        Assert.Equal("Not ready: no thrust forward|Not ready: no thrust back|Not ready: no thrust left|" +
                     "Not ready: no thrust right|Not ready: no thrust up|Not ready: no thrust down",
            string.Join("|", missing));
    }

    public static void DialogTexts()
    {
        var texts = UiTexts.Current;
        Assert.Equal("LW Auto Miner|Miner|Resources|Cargo|Ore|Start|Dock|Stop|Dock all|Stop all|Close", string.Join("|",
            UiTexts.PluginTitle, texts.MinerColumn, texts.ResourcesColumn, texts.CargoColumn, texts.OreColumn,
            texts.StartButton, texts.DockButton, texts.StopButton, texts.DockAllButton, texts.StopAllButton,
            texts.CloseButton));
        Assert.Equal("Battery 85%", texts.Battery(texts.Percent(84.6)));
        Assert.Equal("Hydrogen –", texts.Hydrogen(UiTexts.NoValue));
        Assert.Equal("85 / 140 t", texts.Cargo(85, 140));
        Assert.Equal("85 / – t", texts.Cargo(85, null));
        Assert.Equal("obstacle - Rock|unknown object|terrain or object",
            string.Join("|", FlightText.Obstacle("Rock"), texts.UnknownObject, texts.TerrainOrObject));
    }

    public static void EveryStopReasonText()
    {
        var expected = new[]
        {
            "error (see log)", "emergency stop (F3)", "stop button", "off the line", "ship rotated", "too fast",
            "wrong direction", "mother ship moved", "someone in cockpit", "time limit", "obstacle", "disconnect failed",
            "parking brake still on", "mouse-aim steering active", "dampeners off", "no thrust", "no working gyroscope",
            "ship lost", "world is closing", "turn failed", "back out blocked", "docking failed", "stuck",
            "error (see log)"
        };
        var actual = Enum.GetValues<StopReason>().Select(FlightText.Describe).ToArray();
        Assert.Equal(string.Join("|", expected), string.Join("|", actual));
    }
}
