using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class WayHomeTests
{
    public static void TheWayHomeStartsAfterTheMotherShipWasStillForFiveSeconds()
    {
        WayHomeWatch watch = new();
        Assert.Equal(WayHomeWait.Settling, watch.Update(true, 0, 4.9), "not yet");
        Assert.Equal(WayHomeWait.Ready, watch.Update(true, 0.05, 0.2), "five seconds");
    }

    public static void AMovingMotherShipStartsTheFiveSecondsAgain()
    {
        WayHomeWatch watch = new();
        watch.Update(true, 0, 4);
        Assert.Equal(WayHomeWait.MotherMoving, watch.Update(true, 2, 0.1), "moving");
        Assert.Equal(WayHomeWait.Settling, watch.Update(true, 0, 4), "counted from the start");
    }

    public static void WithoutALinkItWaitsHoweverStillSheIs()
    {
        WayHomeWatch watch = new();
        Assert.Equal(WayHomeWait.NoSignal, watch.Update(false, 0, 60), "no link");
        Assert.Equal(WayHomeWait.Settling, watch.Update(true, 0, 1), "the time starts with the link");
    }

    public static void TheMinerLooksForTheWayHomeOutOfTheRockAndLetsTheMotherShipMoveUntilThen()
    {
        Assert.Equal(FlightState.FindWayHome, Transitions.Next(FlightState.Align, FlightSignal.Completed), "out of the rock");
        Assert.Equal(FlightState.FlyHome, Transitions.Next(FlightState.FindWayHome, FlightSignal.Completed), "found");
        Assert.True(Transitions.AllowsMotherMotion(FlightState.DrillCollect), "drilling");
        Assert.True(Transitions.AllowsMotherMotion(FlightState.FindWayHome), "waiting");
        Assert.False(Transitions.AllowsMotherMotion(FlightState.FlyHome), "flying home");
        Assert.False(Transitions.AllowsMotherMotion(FlightState.Dock), "docking");
    }

    public static void TheMotherShipMayMoveUpToTheWayHome()
    {
        foreach (FlightState state in new[] { FlightState.Undock, FlightState.Depart, FlightState.Turn, FlightState.Approach })
        {
            Assert.True(Transitions.AllowsMotherMotion(state), state.ToString());
            Assert.False(Transitions.MayLoseMother(state), $"{state}: she must still be there");
        }
        foreach (FlightState state
            in new[] { FlightState.FlyHome, FlightState.HomeAlign, FlightState.LineUp, FlightState.Dock })
            Assert.False(Transitions.AllowsMotherMotion(state), state.ToString());
    }

    public static void TheSavedCornersEndAtTheFirstOneFartherFromHomeThanTheOneBefore()
    {
        double[] corners = { 300, 250, 260, 100, 50 }; // distances from home, the miner stands at 400
        double[] kept = WayBack.NotFurther(corners, 400, d => d);
        Assert.Equal(2, kept.Length, "300, 250; 260 is farther than 250");
        Assert.Equal(0, WayBack.NotFurther(corners, 200, d => d).Length, "the first is farther than the miner: all forgotten");
        Assert.Equal(3, WayBack.NotFurther(new double[] { 300, 300.2, 100 }, 400, d => d).Length, "half a metre or less counts as the same distance");
    }
}
