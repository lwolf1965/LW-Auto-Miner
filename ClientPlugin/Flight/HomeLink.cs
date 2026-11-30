using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Flight;

/// <summary>The game's antenna link between a miner and its home. Server update thread only. Read only.</summary>
internal static class HomeLink
{
    private static bool failed;

    /// <summary>The game ignores antennas that are off or without power. A link that cannot be read counts as none.</summary>
    public static bool Linked(Session session, CubeGridComponent miner, CubeGridComponent home)
    {
        try
        {
            return session.SessionComponents.Single<AntennaConnectionsSessionComponent>()
                .IsConnected(miner.Entity, home.Entity);
        }
        catch (Exception e)
        {
            if (!failed) FlightLog.Warn("LINK the antenna link cannot be read: " + e);
            failed = true;
            return false;
        }
    }

    /// <summary>For the log: each antenna of the grid and whether it works and gets power.</summary>
    public static string Antennas(GridInfo grid)
    {
        try
        {
            if (grid == null) return "not seen";
            List<string> antennas = grid.Blocks
                .Where(b => b.Entity.TryGet<AntennaComponent>() != null)
                .Select(b => $"'{b.Name}' working={b.Block.Working} " +
                             $"supplied={b.Entity.TryGet<PowerableBlockComponent>()?.Supplied.ToString() ?? "-"}")
                .ToList();
            return antennas.Count == 0 ? "none" : string.Join(", ", antennas);
        }
        catch (Exception e)
        {
            return "cannot be read: " + e.Message;
        }
    }
}
