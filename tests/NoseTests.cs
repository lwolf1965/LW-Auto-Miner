using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

/// <summary>"Nose is always where the drills look" (Lone), including the ways players and testers can mount drills.</summary>
public static class NoseTests
{
    private static readonly Vector3 Forward = new(0, 0, -1), Backward = new(0, 0, 1), Up = new(0, 1, 0);

    private static void Nose(Vector3 expected, string expectedName, params Vector3[] drills)
    {
        Assert.True(ShipAxes.TryNose(drills, out Vector3 axis, out string name), "a nose was expected");
        Assert.Equal(expected, axis, "axis");
        Assert.Equal(expectedName, name, "name");
    }

    private static void Unclear(string why, params Vector3[] drills)
    {
        Assert.False(ShipAxes.TryNose(drills, out Vector3 axis, out string name), why);
        Assert.Equal(default(Vector3), axis, why + ": no axis may leak out");
        Assert.Equal(null, name, why + ": no name may leak out");
    }

    public static void NoDrills() => Unclear("no drills");

    public static void OneDrillOnEveryAxis()
    {
        foreach ((Vector3 axis, string name) in ShipAxes.All) Nose(axis, name, axis * 2);
    }

    /// <summary>Drills mounted backwards relative to the cockpit: the drills still win. The cockpit is not read.</summary>
    public static void DrillsBackToTheCockpit() => Nose(Backward, "backward", Backward * 3, Backward * 3);

    /// <summary>The cut point need not be exactly in line with the drill block's origin.</summary>
    public static void SmallSidewaysOffsetStillGivesTheAxis() =>
        Nose(Forward, "forward", new Vector3(0.3f, 0.2f, -2), new Vector3(-0.3f, 0.2f, -2));

    public static void OneOppositeDrillRefuses() => Unclear("opposite drill", Forward * 2, Forward * 2, Backward * 2);

    public static void OneSidewaysDrillRefuses() => Unclear("sideways drill", Forward * 2, Up * 2);

    /// <summary>The odd drill must be found wherever it is in the list; there is no majority vote.</summary>
    public static void TheOddDrillIsFoundAtAnyPlace()
    {
        for (int odd = 0; odd < 10; odd++)
        {
            Vector3[] drills = new Vector3[10];
            for (int i = 0; i < drills.Length; i++) drills[i] = i == odd ? Up * 2 : Forward * 2;
            Unclear($"odd drill at {odd}", drills);
        }
    }

    public static void CutOnTheBlockGivesNoDirection()
    {
        Unclear("zero", Vector3.Zero);
        Unclear("too close", new Vector3(0, 0, -0.05f));
        Unclear("one good, one too close", Forward * 2, Vector3.Zero);
    }

    public static void BrokenNumbersRefuse() => Unclear("not a number", new Vector3(float.NaN, 0, -2));

    public static void SideAxesAreAcrossTheNose()
    {
        foreach ((Vector3 axis, string name) in ShipAxes.All)
        {
            (Vector3 a, Vector3 b) = ShipAxes.SideAxes(axis);
            Assert.Equal(0f, Vector3.Dot(axis, a), name + " side A");
            Assert.Equal(0f, Vector3.Dot(axis, b), name + " side B");
            Assert.Equal(0f, Vector3.Dot(a, b), name + " A against B");
            Assert.Equal(1f, a.Length(), name + " A length");
            Assert.Equal(1f, b.Length(), name + " B length");
        }
    }
}
