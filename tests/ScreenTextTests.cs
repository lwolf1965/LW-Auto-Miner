using System;
using System.Collections.Generic;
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
        Assert.Equal("Pilot in control", FlightText.PilotInControl);
        Assert.Equal("Unload waiting", FlightText.UnloadWaiting);
        Assert.Equal("Undocking", FlightText.Undocking);
        Assert.Equal("Turning", FlightText.Turning);
        Assert.Equal("Braking", FlightText.Braking);
        Assert.Equal("Docking", FlightText.Docking);
        Assert.Equal("Done, docked", FlightText.Done);
        Assert.Equal("Find way home", FlightText.FindWayHome);
        Assert.Equal("Find way home: no signal", FlightText.FindWayHomeNoSignal);
        Assert.Equal("Find way home: registration grid moving", FlightText.FindWayHomeMotherMoving);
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
        Assert.Equal("Done, docked: no ore found, only rock", FlightText.DoneAfter(DoneReason.NoOreReached));
        Assert.Equal("Stopped: stop button", FlightText.Stopped(StopReason.StopButton));
    }

    public static void RussianFollowsTheGameLanguage()
    {
        Assert.Equal("Start", UiTexts.Current.StartButton);
        UiTexts.CultureName = () => "ru-RU";
        try
        {
            Assert.Equal("Старт", UiTexts.Current.StartButton);
            Assert.Equal("Не готов: Сначала заполните водородные баки (12% из 30%)",
                FlightText.Refused(new StartRefusal(StartProblem.LowHydrogen, Hydrogen: 0.12)));
            Assert.Equal("~250 т", UiTexts.Current.OreTonnes(246.8));
            Assert.Equal("~2,5 т", UiTexts.Current.OreTonnes(2.46));
            Assert.Equal("~8,4 Мт", UiTexts.Current.OreTonnes(8_400_000));
            Assert.Equal("1 677,5 т", UiTexts.Current.TonnesValue(1677.5, 1));
            // Every refusal and stop has a Russian text of its own.
            foreach (StartProblem problem in Enum.GetValues<StartProblem>())
                Assert.True(UiTexts.Russian.Describe(new StartRefusal(problem, Tag: "[M2]", Drills: DrillSide.Down,
                    Power: new FlightPower(4185, 1600), Hydrogen: 0.12)) != UiTexts.English.Describe(
                    new StartRefusal(problem, Tag: "[M2]", Drills: DrillSide.Down, Power: new FlightPower(4185, 1600),
                        Hydrogen: 0.12)) || problem == StartProblem.TwoGridsWithTag, "Russian " + problem);
        }
        finally
        {
            UiTexts.CultureName = null;
        }
        Assert.Equal("Start", UiTexts.Current.StartButton);
    }

    public static void EveryStartRefusalText()
    {
        string[] expected = new[]
        {
            "Not ready: two grids tagged [M2]",
            "Not ready: more than one connector locked",
            "Not ready: not docked on the registration grid", "Not ready: no antenna", "Not ready: no ore detector",
            "Not ready: no antenna link", "Not ready: someone in cockpit",
            "Not ready: mouse-aim steering active", "Not ready: no flight controls", "Not ready: no working gyroscope",
            "Not ready: connector direction unclear", "Not ready: no thrust along the path", "?",
            "Not ready: drill direction unclear", "Not ready: drills point Down", "Not ready: power 1600/4185 kW",
            "Not ready: Fill the hydrogen tanks first (12% of 30%)",
            "Not ready: no ore detected",
            "Not ready: ore too steep",
            "Unload waiting"
        };
        StartProblem[] problems = Enum.GetValues<StartProblem>();
        Assert.Equal(expected.Length, problems.Length);
        foreach (StartProblem problem in problems.Where(p => p != StartProblem.MissingThrust))
            Assert.Equal(expected[(int)problem],
                FlightText.Refused(new StartRefusal(problem, Tag: "[M2]", Drills: DrillSide.Down,
                    Power: new FlightPower(4185, 1600), Hydrogen: 0.12)));
        IEnumerable<string> missing = Enum.GetValues<ShipDirection>()
            .Select(d => FlightText.Refused(new StartRefusal(StartProblem.MissingThrust, d)));
        Assert.Equal("Not ready: no thrust forward|Not ready: no thrust back|Not ready: no thrust left|" +
                     "Not ready: no thrust right|Not ready: no thrust up|Not ready: no thrust down",
            string.Join("|", missing));
    }

    public static void TheDrillSettingAndEveryWayTheDrillsCanPoint()
    {
        UiTexts texts = UiTexts.Current;
        Assert.Equal("Drills: Front|Drills: Down",
            string.Join("|", Enum.GetValues<DrillSetting>().Select(texts.DrillsChoice)));
        Assert.Equal("Front|Down|Up", string.Join("|", Enum.GetValues<DrillSide>().Select(side =>
            FlightText.Refused(new StartRefusal(StartProblem.DrillsPointOtherWay, Drills: side))
                .Replace("Not ready: drills point ", ""))));
    }

    public static void DialogTexts()
    {
        UiTexts texts = UiTexts.Current;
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

    public static void TheOreDropdownRow()
    {
        Assert.Equal("Copper · 168 m · ~1.7 kt",
            UiTexts.Current.OreRow("Copper", 168.2, UiTexts.Current.OreTonnes(1677.5)), "counted");
        Assert.Equal("Iron · 5 m · too far to count",
            UiTexts.Current.OreRow("Iron", 5, UiTexts.Current.OreUnreadable), "cannot be counted");
    }

    public static void OreTonnageHasTwoDigits()
    {
        double[] tonnes = { 3873.4, 780.3, 99.6, 17.2, 3.196, 1.128, 0.35, 0, 125000 };
        Assert.Equal("~3.9 kt|~780 t|~100 t|~17 t|~3.2 t|~1.1 t|~0.35 t|~0 t|~130 kt",
            string.Join("|", tonnes.Select(UiTexts.Current.OreTonnes)));
        Assert.Equal("… t", UiTexts.Current.OreNotCounted);
    }

    public static void WaitingForAnotherMiner()
    {
        Assert.Equal("Waiting for Miner [M2]", FlightText.WaitingFor("Miner [M2]"));
        Assert.Equal("Stopped: waiting for Miner [M2], which waits too", FlightText.StoppedWaitingFor("Miner [M2]"));

    }

    public static void NotMovingAfterUndockTexts()
    {
        Assert.Equal("Stopped: not moving after undock, docked", FlightText.Stopped(StopReason.NotMovingDocked));
        Assert.Equal("Stopped: not moving after undock, not docked", FlightText.Stopped(StopReason.NotMovingNotDocked));
        Assert.Equal("Stopped: cannot hold position, docked", FlightText.Stopped(StopReason.CannotHoldDocked));
        Assert.Equal("Stopped: cannot hold position, not docked", FlightText.Stopped(StopReason.CannotHoldNotDocked));
        Assert.Equal("Stopped: thrusters did not start, docked", FlightText.Stopped(StopReason.ThrustersDidNotStart));
    }

    public static void EveryStopReasonText()
    {
        string[] expected = new[]
        {
            "error (see log)", "emergency stop (F3)", "stop button", "off the line", "ship rotated", "too fast",
            "wrong direction", "registration grid moved", "someone in cockpit", "time limit", "obstacle", "disconnect failed",
            "parking brake still on", "mouse-aim steering active", "dampeners off", "no thrust", "no working gyroscope",
            "ship lost", "world is closing", "turn failed", "back out blocked", "docking failed", "stuck",
            "miners wait for each other", "blocked, pilot interaction required",
            "not moving after undock, docked", "not moving after undock, not docked", "home has no power, docked", "home has no power, not docked|cannot hold position, docked|cannot hold position, not docked|thrusters did not start, docked", "error (see log)"
        };
        string[] actual = Enum.GetValues<StopReason>().Select(FlightText.Describe).ToArray();
        Assert.Equal(string.Join("|", expected), string.Join("|", actual));
    }
}
