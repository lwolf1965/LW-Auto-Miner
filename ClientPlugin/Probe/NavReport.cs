using System;
using System.Collections.Generic;
using System.Linq;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.OWT;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using static ClientPlugin.Probe.ProbeLog;
using ClientPlugin.Flight;
using Keen.VRage.DCS.Accessors;

namespace ClientPlugin.Probe;

/// <summary>
/// Read only: one miner's place relative to the mother ship, her connectors, ores and antenna link. Directions are in
/// ship axes (right / up / forward).
/// </summary>
internal static class NavReport
{
    private const int MaxLines = 20;
    private const double BeyondRange = 500; // m; a larger asteroid puts this start point inside the rock

    public static void Write(Session session, ShipScan scan, GridInfo mother, GridInfo miner, OreProbe ore)
    {
        WorldTransform motherPose = ShipAccess.GridTransform(mother.Grid);
        WorldTransform minerPose = ShipAccess.GridTransform(miner.Grid);
        Info($"    NAV {miner.MinerTag}: distances are between grid origins, connector pivots, or miner box centre and ore box centre");
        Try("nav position", () =>
            Info($"      miner from mother, mother axes: {Describe(motherPose, minerPose.Position - motherPose.Position)}"));
        Vector3D centre = BoxCentre(miner, minerPose);
        Try("nav connectors", () => Connectors(mother, miner, minerPose));
        Try("nav ores", () => Ores(session, scan, miner, minerPose, centre, ore));
        Try("nav antenna", () => Antenna(session, mother, miner));
        Try("nav antenna distance", () => AntennaDistances(mother, minerPose, centre));
    }

    private static void Connectors(GridInfo mother, GridInfo miner, WorldTransform minerPose)
    {
        List<(BlockInfo Block, ConnectorComponent Connector)> own = ConnectorsOf(miner).ToList();
        if (own.Count == 0)
        {
            Info("      connectors: the miner has none");
            return;
        }
        List<(BlockInfo Block, ConnectorComponent Connector)> targets = ConnectorsOf(mother).ToList();
        foreach ((BlockInfo ownBlock, ConnectorComponent ownConnector) in own)
        {
            Vector3D from = ownConnector.WorldSpacePivotTransform.Position;
            Info($"      from miner connector '{ownBlock.Name}' to {targets.Count} mother connector(s), miner axes:");
            foreach ((BlockInfo block, ConnectorComponent connector) in targets
                         .OrderBy(t => Vector3D.Distance(from, t.Connector.WorldSpacePivotTransform.Position))
                         .Take(MaxLines))
            {
                Vector3D to = connector.WorldSpacePivotTransform.Position;
                Info($"        '{block.Name}' locked={connector.IsConnected} working={block.Block.Working}: {Describe(minerPose, to - from)}");
            }
        }
    }

    private static IEnumerable<(BlockInfo Block, ConnectorComponent Connector)> ConnectorsOf(GridInfo grid)
    {
        foreach (BlockInfo block in grid.Blocks)
        {
            ConnectorComponent connector = block.Entity.TryGet<ConnectorComponent>();
            if (connector != null) yield return (block, connector);
        }
    }

    private static void Ores(Session session, ShipScan scan, GridInfo miner, WorldTransform minerPose, Vector3D centre,
        OreProbe ore)
    {
        List<(string Name, Vector3D Centre, Vector3D Size, bool FromMother)> deposits = OreSources.For(scan, miner, ore)
            .Select(f => (Name: OreNames.Short(f.Deposit.Material?.ToString()) ?? "?",
                Centre: f.Deposit.Bounds.Center, Size: f.Deposit.Bounds.Size, f.FromMother))
            .ToList();
        Info($"      ores usable: {deposits.Count} (from mother ship: {deposits.Count(d => d.FromMother)}), nearest first, from miner box centre, miner axes:");
        RockRay rock = new(session, miner.Grid);
        foreach ((string Name, Vector3D Centre, Vector3D Size, bool FromMother) deposit
            in deposits.OrderBy(d => Vector3D.Distance(centre, d.Centre)).Take(MaxLines))
        {
            Info($"        {deposit.Name} [{(deposit.FromMother ? "mother" : "miner")}]: {Describe(minerPose, deposit.Centre - centre)} " +
                 $"boxSize=({deposit.Size.X:0},{deposit.Size.Y:0},{deposit.Size.Z:0}) " +
                 $"boxCentreWorld=({deposit.Centre.X:0.0},{deposit.Centre.Y:0.0},{deposit.Centre.Z:0.0})");
            Try("nav rock", () => Info($"          {RockLine(rock, centre, deposit.Centre)}"));
        }
    }

    /// <summary>
    /// Rock on the straight line to an ore box centre, from the miner and from a point beyond the centre looking back.
    /// Thin rays: they say nothing about the width of the miner.
    /// </summary>
    private static string RockLine(RockRay rock, Vector3D from, Vector3D target)
    {
        double distance = Vector3D.Distance(from, target);
        if (distance < 0.1) return "rock: miner is at the box centre";
        Vector3D direction = (target - from) * (1 / distance);

        RockRay.Result near = rock.Cast(from, target);
        string fromMiner = near.Rock is { } hit
            ? $"rock at {hit:0.0} m, box centre {distance - hit:0.0} m beyond it"
            : "clear (no rock hit up to the box centre)";

        RockRay.Result far = rock.Cast(target + direction * BeyondRange, target);
        string fromBeyond = far.Rock is { } back
            ? $"first rock surface {BeyondRange - back:0.0} m past the box centre"
            : "no rock hit";
        return $"rock: {fromMiner}; looking back from {BeyondRange:0} m past the centre: {fromBeyond} " +
               $"[hits all/rock: {near.AllHits}/{near.RockHits}, back {far.AllHits}/{far.RockHits}]";
    }

    private static void Antenna(Session session, GridInfo mother, GridInfo miner)
    {
        int minerCount = miner.Blocks.Count(b => b.Entity.TryGet<AntennaComponent>() != null);
        int motherCount = mother.Blocks.Count(b => b.Entity.TryGet<AntennaComponent>() != null);
        AntennaConnectionsSessionComponent connections = session.SessionComponents.Single<AntennaConnectionsSessionComponent>();
        Info($"      antennas: miner={minerCount} mother={motherCount} " +
             $"gameLinkMinerToMother={connections.IsConnected(miner.Grid.Entity, mother.Grid.Entity)} " +
             $"gameLinkMotherToMiner={connections.IsConnected(mother.Grid.Entity, miner.Grid.Entity)}");
    }

    /// <summary>To compare with the game's ship marker, which points at the mother ship's antenna.</summary>
    private static void AntennaDistances(GridInfo mother, WorldTransform minerPose, Vector3D centre)
    {
        foreach (BlockInfo block in mother.Blocks.Where(b => b.Entity.TryGet<AntennaComponent>() != null))
        {
            Vector3D position = block.Entity.Data.Get<ObservedWorldTransform>().Transform.Position;
            Info($"      from miner box centre to mother antenna '{block.Name}', miner axes: {Describe(minerPose, position - centre)} " +
                 $"antennaRange={block.Entity.TryGet<AntennaComponent>().Definition.MaxBroadcastRange:0} m");
        }
    }

    private static Vector3D BoxCentre(GridInfo miner, WorldTransform pose)
    {
        DEntityContext data = miner.Grid.Entity.Data;
        if (!data.Has<BoundingBoxData>()) return pose.Position;
        Vector3 local = data.Get<BoundingBoxData>().BoundingBox.Center;
        return pose.ToWorld(local);
    }

    private static string Describe(WorldTransform frame, Vector3D offset)
    {
        Vector3 local = Vector3.Transform((Vector3)offset, Quaternion.Inverse(frame.Orientation));
        return $"{offset.Length():0.0} m ({Part(local.X, "right", "left")}, {Part(local.Y, "up", "down")}, " +
               $"{Part(-local.Z, "forward", "back")})";
    }

    private static string Part(float value, string positive, string negative) =>
        $"{Math.Abs(value):0.0} {(value >= 0 ? positive : negative)}";
}
