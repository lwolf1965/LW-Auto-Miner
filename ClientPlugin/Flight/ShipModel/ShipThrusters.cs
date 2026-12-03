using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;

namespace ClientPlugin.Flight;

/// <summary>
/// The thrusters of a ship that are switched off, and the switch. A miner may park with its thrusters off to save
/// power or hydrogen; the plugin switches them on at the undock and leaves them on (Lone 3 Dec). Server update thread only.
/// </summary>
internal sealed class ShipThrusters
{
    private readonly Ship ship;

    public ShipThrusters(Ship ship) => this.ship = ship;

    /// <summary>Thrusters that are whole but switched off. A damaged one is not here: it cannot be switched on.</summary>
    private List<(BlockInfo Block, PowerableBlockComponent Switch)> Off() =>
        ship.Info.Blocks
            .Where(b => b.Entity.TryGet<ThrusterComponent>() != null && b.Block.Functional)
            .Select(b => (Block: b, Switch: b.Entity.TryGet<PowerableBlockComponent>()))
            .Where(t => t.Switch is { Enabled: false })
            .ToList();

    /// <summary>The direction numbers of the switched-off thrusters, as <see cref="FlightPowerReader"/> counts them.</summary>
    public List<int> SwitchedOffDirections() =>
        Off().Select(t => (t.Block.Entity.TryGet<CubeBlockComponent>(), t.Block.Entity.TryGet<ThrusterComponent>()))
            .Where(t => t.Item1 != null)
            .Select(t => (int)t.Item1.BlockOrientation.TransformDirection(t.Item2.Definition.ThrustDirection))
            .ToList();

    /// <summary>The directions without thrust, not counting what a switch-on would give.</summary>
    public List<ShipDirection> Missing(ShipThrust thrust) =>
        ThrustCover.Missing(thrust, ShipAccess.MayMiss(ship.Info.Grid), SwitchedOffDirections());

    /// <summary>Switches them on and says how many. One that fails does not stop the others.</summary>
    public int SwitchOn(string tag)
    {
        int switched = 0;
        foreach ((BlockInfo block, PowerableBlockComponent power) in Off())
        {
            try
            {
                power.Enabled = true;
                switched++;
                FlightLog.Info($"{tag} THRUSTER on '{block.Name}': enabled={power.Enabled} working={power.Working}");
            }
            catch (Exception e)
            {
                FlightLog.Error($"{tag} THRUSTER '{block.Name}' could not be switched on: {e}");
            }
        }
        return switched;
    }

    /// <summary>Thrust in all six directions (a direction the gravity makes needless excepted), as the game has it now.</summary>
    public bool Ready() =>
        ShipAccess.TryAllThrust(ship.Info.Grid, out ShipThrust thrust, out _) &&
        thrust.FirstMissingExcept(ShipAccess.MayMiss(ship.Info.Grid)) == null;
}
