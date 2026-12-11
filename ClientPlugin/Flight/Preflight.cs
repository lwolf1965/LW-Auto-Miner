using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// <c>Axis</c> leads out of the dock; <c>Nose</c> is where the drills look. Both are grid axes. <c>ShipPoint</c> is the
/// place in the grid that the flight is measured at. <c>Level</c>: drills down in gravity, flown as
/// <see cref="LevelTravel"/>; then <c>Front</c> is the grid axis the cockpit looks along.
/// </summary>
internal sealed record FlightPlan(
    GridInfo Miner, GridInfo Mother, Entity ConnectorBlock, ConnectorComponent Connector, Vector3 Axis, string AxisName,
    Vector3 Nose, string NoseName, Vector3 ShipPoint, bool Level = false, Vector3 Front = default);

/// <summary>The checks before a flight starts. Read only.</summary>
internal static class Preflight
{
    /// <summary>The plan, or null and the first reason why the miner cannot start.</summary>
    public static FlightPlan Check(Session session, ShipScan scan, GridInfo miner, OreProbe ore,
        out StartRefusal refusal)
    {
        refusal = default;
        if (!HasOwnTag(scan, miner))
        {
            refusal = new StartRefusal(StartProblem.TwoGridsWithTag, Tag: miner.MinerTag);
            return null;
        }
        List<DockLink> links = scan.Links.Where(l => l.Grid == miner).ToList();
        // Home is the grid it is docked on now (no tag): this dock sets its home, whatever it was before.
        GridInfo mother = HomeBook.Docked(scan, miner);
        // Locked with more than one connector (hard to build, possible): the first one on the home is the dock.
        DockLink dock = mother == null ? null : links.FirstOrDefault(l => l.OtherGrid == mother);
        if (dock == null) return Refuse(StartProblem.NotDockedOnMother, out refusal);

        // The miner's own equipment, working (Lone 3 Dec): the antenna for the way home, the detector for the ore.
        Ship ship = Ship.Of(miner);
        if (!ship.Equipment.HasWorkingAntenna) return Refuse(StartProblem.NoAntenna, out refusal);
        if (!ship.Equipment.HasWorkingDetector) return Refuse(StartProblem.NoOreDetector, out refusal);

        // Without the link there is no way home. A link here may still be the miner's own power: Undock checks again.
        if (!HomeLink.Linked(session, miner.Grid, mother.Grid))
            return Refuse(StartProblem.NoAntennaLink, out refusal);

        ConnectorComponent connector = dock.Block.Entity.TryGet<ConnectorComponent>();
        CubeGridComponent grid = miner.Grid;
        if (!CanSteer(miner, out refusal)) return null;
        if (!ShipAccess.TryDepartureAxis(grid, connector, out Vector3 axis, out string axisName))
            return Refuse(StartProblem.ConnectorDirectionUnclear, out refusal);
        // Thrusters that are only switched off count: the undock switches them on.
        if (!CanPush(miner, out refusal, switchedOffCount: true)) return null;
        if (!DrillNose.TryFind(miner, out Vector3 nose, out string noseName))
            return Refuse(StartProblem.DrillDirectionUnclear, out refusal);
        DrillSetting setting = Config.Current.DrillsOf(miner.Name);
        // Seen from gravity, not from the cockpit: a cabin may look any way. In space every miner is Front.
        DrillSide side = DrillSides.Of(nose, ShipAccess.GravityInShipAxes(grid));
        if (!DrillSides.Fits(setting, side))
        {
            refusal = new StartRefusal(StartProblem.DrillsPointOtherWay, Drills: side);
            return null;
        }
        // Level flight turns the cockpit towards the marker: Down needs one.
        Cockpit? cockpit = ShipAccess.Cockpit(miner);
        if (setting == DrillSetting.Down && cockpit == null)
            return Refuse(StartProblem.DrillDirectionUnclear, out refusal);
        // In space there is no "level": a miner with its drills down flies nose first like any other.
        bool level = setting == DrillSetting.Down && !ThrustRules.InSpace(ShipAccess.Gravity(grid).Length());
        // Docked, the base powers every thruster: only the miner's own power counts after the unlock.
        FlightPower power = ship.Power.Flight();
        if (!power.Enough)
        {
            refusal = new StartRefusal(StartProblem.LowPower, Power: power);
            return null;
        }
        // Hydrogen tanks, if the miner has any: Charge.Share is null without tanks.
        double? hydrogen = ship.Power.Hydrogen().Share;
        if (!HydrogenRule.Enough(hydrogen))
        {
            refusal = new StartRefusal(StartProblem.LowHydrogen, Hydrogen: hydrogen);
            return null;
        }
        if (OreTargets.List(scan, miner, ore).Count == 0) return Refuse(StartProblem.NoOreDetected, out refusal);
        // Last, so that the other reasons show first.
        if (ShipAccess.ReadCargoLoad(miner).OverMax) return Refuse(StartProblem.CargoOverMaximum, out refusal);

        return new FlightPlan(miner, mother, dock.Block.Entity, connector, axis, axisName, nose, noseName,
            DrillNose.ReadShipPoint(miner, nose), level, cockpit?.Front ?? default);
    }

    /// <summary>
    /// In gravity: whether the way to the picked ore is steeper than the miner can fly when full. Not part of
    /// <see cref="Check"/>, as it depends on the ore. The way is the approach: from the end of the departure to the
    /// marker. Logged in gravity.
    /// </summary>
    public static bool OreTooSteep(FlightPlan plan, OreTarget target)
    {
        CubeGridComponent grid = plan.Miner.Grid;
        Vector3 gravity = ShipAccess.Gravity(grid);
        double strength = gravity.Length();
        // A miner with its drills down flies level: it never has its nose up or down a slope.
        if (plan.Level || ThrustRules.InSpace(strength)) return false;
        CargoLoad load = ShipAccess.ReadCargoLoad(plan.Miner);
        if (load.MaxMass is not { } maxCargo || !ShipAccess.TryAllThrust(grid, out ShipThrust gridThrust, out double mass))
        {
            FlightLog.Warn($"{plan.Miner.MinerTag} ROUTE steepness not checked: thrust or cargo limit not readable");
            return false;
        }
        ShipThrust thrust = ThrustRules.AlongDrills(gridThrust, plan.Nose);
        Vector3 out20 = Vector3.Transform(plan.Axis, ShipAccess.GridTransform(grid).Orientation) *
                        (float)MiningScenario.Departure.Length;
        Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(grid), target.Position) - out20;
        double fullMass = mass - load.CargoMass + maxCargo;
        double slope = SteepRule.SlopeDegrees(way, gravity);
        double most = SteepRule.MaxDegrees(thrust.Forward, thrust.Backward, fullMass, strength);
        bool down = Vector3.Dot(way, gravity) > 0;
        FlightLog.Info($"{plan.Miner.MinerTag} ROUTE to '{target.Ore}': {way.Length():0.0} m, slope={slope:0.0} deg " +
                       $"{(down ? "down" : "up")}, most when full={most:0.0} deg (ahead={thrust.Forward:0} " +
                       $"back={thrust.Backward:0} N, fullMass={fullMass:0} kg, gravity={strength:0.000} m/s2, " +
                       $"gravityWorld={gravity}){(slope > most ? " TOO STEEP" : "")}");
        return slope > most;
    }

    /// <summary>The connector of a loaded miner this close to the saved place is the one it docked with.</summary>
    private const double SameConnector = 0.5;

    /// <summary>
    /// The plan to bring a miner home from a saved flight, or null with the reason for the log. The dock axis comes
    /// from the record; the connector and the drills must still be where they were. Read only.
    /// </summary>
    public static FlightPlan CheckResume(ShipScan scan, GridInfo miner, SavedFlight saved, out string problem)
    {
        problem = null;
        if (!HasOwnTag(scan, miner)) return Problem($"two grids tagged {miner.MinerTag}", out problem);
        if (miner.Home == null) return Problem("no registration grid", out problem);
        if (scan.Links.Any(l => l.Grid == miner)) return Problem("a connector of the miner is locked", out problem);
        if (!CanSteer(miner, out StartRefusal refusal) || !CanPush(miner, out refusal, switchedOffCount: false))
            return Problem(FlightText.Refused(refusal), out problem);

        // The saved point, so that the saved places fit.
        Vector3 shipPoint = saved.Dock.ShipPoint.ToVector3();
        Pose pose = FlightContext.GridPoseOf(miner.Grid).At(shipPoint);
        Vector3 pivot = saved.Dock.PivotInShip.ToVector3();
        (BlockInfo Block, ConnectorComponent Connector, float Off) nearest = miner.Blocks
            .Select(b => (Block: b, Connector: b.Entity.TryGet<ConnectorComponent>()))
            .Where(c => c.Connector != null)
            .Select(c => (c.Block, c.Connector,
                Off: (pose.ToLocal(c.Connector.WorldSpacePivotTransform.Position) - pivot).Length()))
            .OrderBy(c => c.Off)
            .FirstOrDefault();
        if (nearest.Connector == null) return Problem("the miner has no connector", out problem);
        FlightLog.Info($"{miner.MinerTag} RESUME connector '{nearest.Block.Name}' is {nearest.Off:0.000} m from the saved place");
        if (nearest.Off > SameConnector) return Problem("the connector used for docking is gone", out problem);

        Vector3 savedNose = saved.Dock.Nose.ToVector3();
        if (!DrillNose.TryFind(miner, out Vector3 nose, out string noseName) || Vector3.Dot(nose, savedNose) < 0.99f)
            return Problem($"the drills do not point to ship-{saved.Dock.NoseName} as saved", out problem);
        Cockpit? cockpit = ShipAccess.Cockpit(miner);
        if (saved.Level && cockpit == null) return Problem("no cockpit, needed for level flight", out problem);

        return new FlightPlan(miner, miner.Home, nearest.Block.Entity, nearest.Connector,
            saved.Dock.OutAxis.ToVector3(), saved.Dock.AxisName, nose, noseName, shipPoint, saved.Level,
            cockpit?.Front ?? default);
    }

    /// <summary>A tag is used once per home; miners of other mother ships may have it too.</summary>
    private static bool HasOwnTag(ShipScan scan, GridInfo miner) =>
        scan.Miners.Count(m => m.MinerTag == miner.MinerTag && m.Home == miner.Home) == 1;

    private static FlightPlan Problem(string why, out string problem)
    {
        problem = why;
        return null;
    }

    private static bool CanSteer(GridInfo miner, out StartRefusal refusal)
    {
        refusal = default;
        CubeGridComponent grid = miner.Grid;
        // A pilot in the seat does not refuse a start (Lone 3 Dec): the player may sit there to recharge.
        if (ShipAccess.SteeringModeActive(grid)) refusal = new StartRefusal(StartProblem.SteeringModeActive);
        else if (!ShipAccess.HasControlData(grid)) refusal = new StartRefusal(StartProblem.NoFlightControls);
        else if (!ShipAccess.HasWorkingGyro(miner)) refusal = new StartRefusal(StartProblem.NoWorkingGyro);
        else return true;
        return false;
    }

    /// <summary>
    /// A ship that cannot push itself in all six directions is broken: no flight. In gravity with air it may be without
    /// thrust down (<see cref="ThrustRules.MayMiss"/>).
    /// </summary>
    /// <param name="switchedOffCount">A saved flight home is flown with the thrusters as they are: they must be on.</param>
    private static bool CanPush(GridInfo miner, out StartRefusal refusal, bool switchedOffCount)
    {
        refusal = default;
        if (!ShipAccess.TryAllThrust(miner.Grid, out ShipThrust thrust, out _))
            refusal = new StartRefusal(StartProblem.NoThrustAlongPath);
        else if ((switchedOffCount
                      ? Ship.Of(miner).Thrusters.Missing(thrust)
                      : ThrustCover.Missing(thrust, ShipAccess.MayMiss(miner.Grid), System.Array.Empty<int>()))
                 .Select(d => (ShipDirection?)d).FirstOrDefault() is { } missing)
            refusal = new StartRefusal(StartProblem.MissingThrust, missing);
        else return true;
        return false;
    }

    private static FlightPlan Refuse(StartProblem problem, out StartRefusal refusal)
    {
        refusal = new StartRefusal(problem);
        return null;
    }
}
