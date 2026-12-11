using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.DCS.Components;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The first dock of a miner sets its home, and a dock on another connector or grid changes it (Lone 4 Dec
/// 21:53). No name tag is needed (Lone 9 Dec). Parked next to a grid without a connection counts for nothing. The home is kept as a record in the
/// saved-flights file, with the mother ship's grid id, so that it is there after a load whatever the miner did.
/// </summary>
internal static class HomeRegistry
{
    private static readonly Dictionary<string, string> Last = new();

    /// <summary>Keeps a grid id as a home. Null is ignored.</summary>
    public static void Know(string id) => HomeIds.Know(id);

    /// <summary>The grid was a miner's home, so it is one when no miner is docked on it.</summary>
    public static bool IsKnown(CubeGridComponent grid) => IdOf(grid) is { } id && HomeIds.IsKnown(id);

    public static string IdOf(CubeGridComponent grid)
    {
        try { return grid.Entity.DEntity.ToString(); }
        catch (Exception) { return null; }
    }

    public static void Forget() => Last.Clear();

    /// <summary>Called for every scan: a docked miner whose dock is not the one last kept is kept now. Never fails.</summary>
    public static void Update(ShipScan scan)
    {
        foreach (GridInfo miner in scan.Miners)
        {
            try
            {
                List<DockLink> links = scan.Links.Where(l => l.Grid == miner).ToList();
                if (links.Count == 0 || HomeBook.Docked(scan, miner) is not { } mother) continue;
                // Docked with more than one connector: the first one that holds the mother ship (Lone 11 Dec).
                DockLink link = links.First(l => l.OtherGrid == mother);
                ConnectorComponent connector = link.Block.Entity.TryGet<ConnectorComponent>();
                if (connector == null) continue;
                string key = $"{IdOf(mother.Grid)}|{link.Block.Name}";
                Know(IdOf(mother.Grid));
                if (Last.TryGetValue(miner.Key, out string before) && before == key) continue;
                // The miner's own config keeps the home (Lone 11 Dec): docking sets it, no flight does.
                MinerSettings.SetHome(miner.Name, new MinerHome(mother.Name, IdOf(mother.Grid), link.Block.Name));
                if (!ShipAccess.TryDepartureAxis(miner.Grid, connector, out Vector3 axis, out string axisName) ||
                    !DrillNose.TryFind(miner, out Vector3 nose, out string noseName)) continue;
                Vector3 shipPoint = DrillNose.ReadShipPoint(miner, nose);
                DockPose home = DockPose.Capture(FlightContext.GridPoseOf(mother.Grid),
                    FlightContext.GridPoseOf(miner.Grid).At(shipPoint), connector.WorldSpacePivotTransform.Position, axis,
                    ShipAccess.BoxCentreInGrid(miner.Grid) - shipPoint);
                SavedFlight record = new()
                {
                    MinerTag = miner.MinerTag,
                    MinerName = miner.Name,
                    MotherName = mother.Name,
                    MotherId = IdOf(mother.Grid),
                    SavedAt = DateTime.Now,
                    Why = "home registration (docked)",
                    State = FlightState.Undock,
                    Ship = SavedPose.From(FlightContext.GridPoseOf(miner.Grid)),
                    Dock = SavedDock.From(home, axisName, nose, noseName, shipPoint),
                    Target = new SavedTarget("None", null, SavedVector.From(Vector3D.Zero), SavedVector.From(Vector3D.Zero),
                        "home", false)
                };
                FlightSaveStore.Add(record);
                Last[miner.Key] = key;
                FlightLog.Info($"{miner.MinerTag} HOME registered: docked on '{mother.Name}' (grid {record.MotherId}) with " +
                               $"connector '{link.Block.Name}'" + (before == null ? "" : $", before: {before}"));
            }
            catch (Exception e)
            {
                FlightLog.Warn($"{miner.MinerTag} HOME registration failed: {e.Message}");
            }
        }
    }
}
