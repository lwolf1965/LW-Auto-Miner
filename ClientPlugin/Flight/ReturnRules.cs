using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal static class ReturnRules
{
    public static bool Aligned(double offLine, double turnedDegrees) =>
        offLine <= MiningScenario.AlignedOffLine && turnedDegrees <= MiningScenario.AlignedTurned;

    /// <summary>The drill line shift after a further sideways move, never longer than <paramref name="limit"/>.</summary>
    public static Vector3 Shifted(Vector3 shift, Vector3 moved, double limit)
    {
        Vector3 next = shift + moved;
        float length = next.Length();
        return length > limit ? next * (float)(limit / length) : next;
    }
}
