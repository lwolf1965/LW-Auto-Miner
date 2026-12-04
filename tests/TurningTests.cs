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

    public static void ALightShipKeepsTheCapAndAHeavyOneGetsMore()
    {
        Vector3 thrust = new(1_895_631, 1_895_631, 3_791_262);
        Vector3 force = new(0, 600 * 3_263_268f / 1000, 0);
        Assert.True(ThrustMath.TryDrive(thrust, thrust, force, Vector3.Zero, out Vector3 light, 1000), "light");
        Assert.Near(0.3, light.Y, "light ship, capped");
        Assert.True(ThrustMath.TryDrive(thrust, thrust, new Vector3(0, 1_900_000, 0), Vector3.Zero, out Vector3 heavy, 3_263_268), "heavy");
        Assert.True(heavy.Y > 0.5 && heavy.Y <= 0.9f, $"heavy {heavy.Y}");
        Assert.Near(0.3, FlightLimits.InputCap(0, thrust.Y), "unknown mass");
    }

    public static void AHeavyShipGetsMoreThanTheCapOnAStraightLeg()
    {
        Assert.True(FlightMath.TryInput(0.6, 3_225_401, 1_895_631, 1_895_631, out float heavy), "heavy");
        Assert.True(heavy > 0.5f && heavy <= 0.9f, $"heavy {heavy}");
        Assert.True(FlightMath.TryInput(500, 1000, 100_000, 100_000, out float light), "light");
        Assert.Near(0.3, light, "light ship keeps the cap");
    }
}
