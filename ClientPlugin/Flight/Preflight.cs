using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary><c>Axis</c> leads out of the dock; <c>Nose</c> is where the drills look. Both are grid axes.</summary>
internal sealed record FlightPlan(
    GridInfo Miner, GridInfo Mother, Entity ConnectorBlock, ConnectorComponent Connector, Vector3 Axis, string AxisName,
    Vector3 Nose, string NoseName);

/// <summary>The checks before a flight starts. Read only.</summary>
internal static class Preflight
{
    /// <summary>The first version flies one miner.</summary>
    private const string OnlyMinerTag = "[M1]";

    /// <summary>The plan, or null and the first reason why the miner cannot start.</summary>
    public static FlightPlan Check(ShipScan scan, GridInfo miner, OreProbe ore, out StartRefusal refusal)
    {
        refusal = default;
        if (miner.MinerTag != OnlyMinerTag) return Refuse(StartProblem.OnlyFirstMiner, out refusal);
        if (scan.Miners.Count(m => m.MinerTag == OnlyMinerTag) > 1) return Refuse(StartProblem.TwoGridsWithTag, out refusal);
        if (scan.Mothers.Count == 0) return Refuse(StartProblem.NoMotherTag, out refusal);
        if (scan.Mothers.Count > 1) return Refuse(StartProblem.SeveralMothers, out refusal);

        var mother = scan.Mothers[0].Grid;
        var links = scan.Links.Where(l => l.Grid == miner).ToList();
        if (links.Count != 1 || links[0].OtherGrid != mother)
            return Refuse(links.Count > 1 ? StartProblem.SeveralConnectorsLocked : StartProblem.NotDockedOnMother, out refusal);

        var connector = links[0].Block.Entity.TryGet<ConnectorComponent>();
        var grid = miner.Grid;
        if (ShipAccess.HasPilot(miner)) return Refuse(StartProblem.SomeoneInCockpit, out refusal);
        if (ShipAccess.SteeringModeActive(grid)) return Refuse(StartProblem.SteeringModeActive, out refusal);
        if (!ShipAccess.HasControlData(grid)) return Refuse(StartProblem.NoFlightControls, out refusal);
        if (!ShipAccess.HasWorkingGyro(miner)) return Refuse(StartProblem.NoWorkingGyro, out refusal);
        if (!ShipAccess.TryDepartureAxis(grid, connector, out var axis, out var axisName))
            return Refuse(StartProblem.ConnectorDirectionUnclear, out refusal);

        // A ship that cannot push itself in all six directions is broken: no start.
        if (!ShipAccess.TryAllThrust(grid, out var thrust, out _))
            return Refuse(StartProblem.NoThrustAlongPath, out refusal);
        if (thrust.FirstMissingDirection is { } missing)
        {
            refusal = new StartRefusal(StartProblem.MissingThrust, missing);
            return null;
        }
        if (!DrillNose.TryFind(miner, out var nose, out var noseName))
            return Refuse(StartProblem.DrillDirectionUnclear, out refusal);
        if (MinerRows.Ores(scan, miner, ore).Count == 0) return Refuse(StartProblem.NoOreDetected, out refusal);
        // Last, so that the other reasons show first.
        if (ShipAccess.ReadCargoLoad(miner).OverMax) return Refuse(StartProblem.CargoOverMaximum, out refusal);

        return new FlightPlan(miner, mother, links[0].Block.Entity, connector, axis, axisName, nose, noseName);
    }

    private static FlightPlan Refuse(StartProblem problem, out StartRefusal refusal)
    {
        refusal = new StartRefusal(problem);
        return null;
    }
}
