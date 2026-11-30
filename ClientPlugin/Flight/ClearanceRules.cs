using System;
using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The room on one side of the ship box, from that side's face to the nearest rock the rays hit. Null: no rock within
/// the ray range. Below zero: rock inside the box (the real ship may be smaller than its box). <c>Where</c> is the part
/// of the ship it was found at.
/// </summary>
internal readonly record struct SideRoom(Vector3 Axis, string Name, double? Metres, string Where);

/// <summary>A sideways move towards the roomy side.</summary>
internal readonly record struct CentreMove(Vector3 Axis, string Name, double Metres);

/// <summary>What to do with the room around the ship. Pure maths.</summary>
internal static class ClearanceRules
{
    /// <summary>
    /// A move off a tight side, if the opposite side has clearly more room: half the difference, so that both sides end
    /// up alike, but never more than <see cref="MiningScenario.CentreMaxShift"/>. Of two such pairs, the more uneven.
    /// </summary>
    public static CentreMove? Centre(IReadOnlyList<SideRoom> sides)
    {
        CentreMove? best = null;
        double bestDifference = 0.0;
        foreach (SideRoom tight in sides)
        {
            SideRoom roomy = sides.First(s => s.Axis == -tight.Axis);
            double near = tight.Metres ?? MiningScenario.ClearanceRange;
            double far = roomy.Metres ?? MiningScenario.ClearanceRange;
            double difference = far - near;
            if (near >= MiningScenario.TightRoom || difference < MiningScenario.CentreDifference) continue;
            if (difference <= bestDifference) continue;
            bestDifference = difference;
            best = new CentreMove(roomy.Axis, roomy.Name, Math.Min(MiningScenario.CentreMaxShift, difference / 2));
        }
        return best;
    }

    /// <summary>
    /// The sides a wiggle pushes to, in order. For a ship with its nose along grid Z: down (it freed a stuck ship in
    /// the tests), up, left, right.
    /// </summary>
    public static IReadOnlyList<Vector3> WigglePushes(Vector3 nose)
    {
        (Vector3 a, Vector3 b) = ShipAxes.SideAxes(nose);
        return new[] { -b, b, -a, a };
    }

    public static string Describe(IEnumerable<SideRoom> sides) => string.Join(", ", sides.Select(s =>
        s.Metres is { } metres ? $"{s.Name}={metres:0.00} ({s.Where})" : $"{s.Name}=clear"));
}
