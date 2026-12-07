using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The last stretch into the dock goes along the dock line. Normally the connector is out from the dock point and the
/// stretch goes in. After a failed catch the game's connector pull can leave the ship beyond the dock point (7 Dec,
/// M5: 0.65 m), and then the way to the dock point is outward. Pure maths.
/// </summary>
internal static class DockApproach
{
    /// <summary>
    /// The ship axis to thrust along: against the out axis to go in, along it to come back out.
    /// </summary>
    /// <param name="way">From the connector to the dock point, in world axes.</param>
    /// <param name="outward">The direction from the dock straight out, in world axes.</param>
    /// <param name="outAxis">The ship axis that points out of the dock when docked.</param>
    public static Vector3 Axis(Vector3 way, Vector3 outward, Vector3 outAxis) =>
        Vector3.Dot(way, outward) > 0 ? outAxis : -outAxis;
}
