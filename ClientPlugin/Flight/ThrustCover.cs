using System;
using System.Collections.Generic;
using System.Linq;

namespace ClientPlugin.Flight;

/// <summary>
/// Which directions have no thrust, when thrusters that are only switched off count as available: the plugin switches
/// them on at the undock (Lone 3 Dec). Pure maths.
/// </summary>
internal static class ThrustCover
{
    /// <summary>
    /// The directions that give no thrust now and have no switched-off thruster on their axis. The axis, not the exact
    /// direction: a thruster that pushes one way and one that pushes the other are told apart only after they are on.
    /// </summary>
    /// <param name="switchedOff">The direction numbers (0 to 5, as <see cref="ShipDirection"/>) of thrusters that are off.</param>
    public static List<ShipDirection> Missing(ShipThrust thrust, ShipDirection? mayMiss, IEnumerable<int> switchedOff)
    {
        HashSet<int> axes = switchedOff.Select(direction => direction / 2).ToHashSet();
        return Enum.GetValues<ShipDirection>()
            .Where(d => d != mayMiss && ThrustRules.In(thrust, d) < ShipThrust.MinimumThrust && !axes.Contains((int)d / 2))
            .ToList();
    }
}
