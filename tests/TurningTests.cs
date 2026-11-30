using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>Flying with the ship turning: input for any force in ship axes, and the way back to the line.</summary>
public static class TurningTests
{
    // Thrust towards +axes and -axes, newtons.
    private static readonly Vector3 Positive = new(1000, 2000, 4000);
    private static readonly Vector3 Negative = new(1000, 1000, 4000);

    private static Vector3 Drive(Vector3 force, Vector3 moving)
    {
        Assert.True(ThrustMath.TryDrive(Positive, Negative, force, moving, out Vector3 input), "possible");
        return input;
    }

    public static void EachAxisGetsTheInputForItsPartOfTheForce()
    {
        Vector3 input = Drive(new Vector3(100, -200, 400), Vector3.Zero);
        Assert.Near(0.1, input.X, "x");
        Assert.Near(-0.2, input.Y, "y, the thrust that way");
        Assert.Near(0.1, input.Z, "z");
    }

    public static void NoAxisIsLeftToTheDampeners()
    {
        Vector3 input = Drive(new Vector3(100, 0, 0), new Vector3(1, -2, 0));
        Assert.True(input.Y == -FlightLimits.MinInput, "with the speed on that axis");
        Assert.True(input.Z == FlightLimits.MinInput, "no speed there");
        Assert.True(Drive(new Vector3(0.01f, 100, 100), Vector3.Zero).X == FlightLimits.MinInput, "a very small force");
    }

    public static void NoInputIsOverTheMaximum()
    {
        Vector3 input = Drive(new Vector3(100000, -100000, 100), Vector3.Zero);
        Assert.Near(FlightLimits.MaxInput, input.X, "x");
        Assert.Near(-FlightLimits.MaxInput, input.Y, "y");
    }

    public static void WithoutThrustInANeededDirectionThereIsNoInput()
    {
        Assert.False(ThrustMath.TryDrive(new Vector3(0, 2000, 4000), Negative, new Vector3(5, 0, 0), Vector3.Zero, out _));
    }

    public static void TheSideCorrectionPullsBackAndIsLimited()
    {
        Vector3 small = FlightMath.SideCorrection(new Vector3(0.05f, 0, 0), new Vector3(0, 0.02f, 0));
        Assert.Near(-0.2, small.X, "against the way off");
        Assert.Near(-0.08, small.Y, "against the speed across");
        Vector3 large = FlightMath.SideCorrection(new Vector3(3, 4, 0), Vector3.Zero);
        Assert.Near(FlightLimits.SideMaxAcceleration, large.Length(), "limited");
        Assert.Near(4.0 / 3, large.Y / large.X, "same direction");
    }

    public static void TheCollectedPartOfTheTunnelMayBeFlownFaster()
    {
        LegProfile leg = MiningScenario.TunnelCollected(30);
        Assert.Near(5, leg.SpeedCap, "cap");
        Assert.True(leg.AbortSpeed > leg.SpeedCap && leg.MaxSeconds >= 300, "abort and time");
        Assert.Near(0.5, MiningScenario.BackOut(30).SpeedCap, "backing out is as before");
    }
}
