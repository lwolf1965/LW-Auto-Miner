using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Where a line that is not finished stopped, mostly with a full cargo: the next trip goes on from here. Depths are
/// metres along the line; a shift is the sideways move of the drill line at that depth. Pure.
/// </summary>
/// <param name="CollectDepth">Where collecting first began on this line: the tunnel is narrower from here on.</param>
internal sealed record ResumePoint(double Depth, Vector3 Shift, double CollectDepth, Vector3 CollectShift)
{
    /// <summary>The drills start to collect again here.</summary>
    public double StartDepth => Depth - MiningScenario.ResumeShort;

    /// <summary>The flight in with the rays ends here at the latest, still before the narrower tunnel.</summary>
    public double RaysDepth => CollectDepth - MiningScenario.ResumeShort;

    /// <summary>
    /// The point after a drilling. The deepest depth of all drillings of the line stays, and so does where collecting
    /// first began. A drilling that never collected changes nothing.
    /// </summary>
    public static ResumePoint After(ResumePoint old, double depth, Vector3 shift,
        (double Depth, Vector3 Shift)? collect)
    {
        if (collect is not { } entry) return old;
        if (old == null) return new ResumePoint(depth, shift, entry.Depth, entry.Shift);
        return depth > old.Depth ? old with { Depth = depth, Shift = shift } : old;
    }
}
