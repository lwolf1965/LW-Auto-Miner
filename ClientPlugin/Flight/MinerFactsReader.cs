using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.GameSystems.Gravity;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;

namespace ClientPlugin.Flight;

/// <summary>Reads <see cref="MinerFacts"/> from the game. Server update thread only. Read only.</summary>
internal static class MinerFactsReader
{
    private const string Electricity = "Electricity";
    private const string HydrogenName = "Hydrogen";

    public static MinerFacts Read(ShipScan scan, GridInfo miner)
    {
        Ship ship = Ship.Of(miner);
        CargoLoad load = ship.Cargo.Load();
        bool hasThrust = ShipAccess.TryAllThrust(miner.Grid, out ShipThrust gridThrust, out double mass);
        bool noseClear = DrillNose.TryFind(miner, out Vector3 nose, out _);
        ShipThrust? thrust = hasThrust && noseClear ? ThrustRules.AlongDrills(gridThrust, nose) : null;
        ShipDirection? mayMiss = noseClear && ShipAccess.MayMiss(miner.Grid) is { } down
            ? ThrustRules.SeenAlongDrills(down, nose)
            : null;
        double? shipMass = ship.Cargo.HeldEmptyWeight ?? (hasThrust && mass > load.CargoMass ? mass - load.CargoMass : null);
        Resources resources = ReadResources(miner);
        List<BlockInfo> drills = miner.Blocks.Where(b => b.Entity.TryGet<DrillComponent>() != null).ToList();
        List<OreDetectorBlockServerComponent> detectors = miner.Blocks
            .Select(b => b.Entity.TryGet<OreDetectorBlockServerComponent>()).Where(d => d != null).ToList();

        return new MinerFacts
        {
            ShipMass = shipMass,
            Cargo = load.CargoMass,
            CargoLimit = load.MaxMass,
            Storage = CargoStorage.Read(miner).Capacity,
            DrillDirectionClear = noseClear,
            Thrust = thrust,
            MissingThrust = thrust is { } along ? Missing(along, mayMiss) : new List<ShipDirection>(),
            MayMiss = mayMiss,
            MinSpeed = ShipAccess.MinSpeed(miner.Grid),
            Gravity = ShipAccess.Gravity(miner.Grid).Length(),
            Thrusters = resources.Thrusters,
            Gyroscopes = Count(miner.Blocks.Where(b => b.Entity.TryGet<GyroscopeComponent>() != null)),
            Battery = ship.Power.Battery().Share,
            Hydrogen = ship.Power.Hydrogen().Share,
            OtherPower = resources.OtherPower,
            PowerDraw = PowerDraw(miner, resources.ElectricityType),
            FlightPower = FlightPowerReader.Read(miner).Total,
            Drills = Count(drills),
            DrillArea = noseClear ? Area(miner, nose) : null,
            HasOreDetector = detectors.Count > 0,
            DetectorRange = detectors.Where(d => d.Detector != null).Select(d => (double?)d.Detector.Range).Max(),
            HasAntenna = OreSources.HasAntenna(miner),
            Mothers = miner.Home != null ? new List<string> { miner.Home.Name } : scan.Mothers.Select(m => m.Grid.Name).ToList(),
        };
    }

    private static List<ShipDirection> Missing(ShipThrust thrust, ShipDirection? mayMiss) =>
        Enum.GetValues<ShipDirection>()
            .Where(d => d != mayMiss && ThrustRules.In(thrust, d) < ShipThrust.MinimumThrust).ToList();

    private static BlockCount Count(IEnumerable<BlockInfo> blocks)
    {
        int working = 0, total = 0;
        foreach (BlockInfo block in blocks)
        {
            total++;
            if (block.Block.Working) working++;
        }
        return new BlockCount(working, total);
    }

    /// <summary>The size of the space the collect cuts pass over, as the line search measures it.</summary>
    private static DrillArea? Area(GridInfo miner, Vector3 nose)
    {
        Vector3 point = DrillNose.ReadShipPoint(miner, nose);
        WorldTransform pose = ShipAccess.GridTransform(miner.Grid);
        Quaternion toShip = Quaternion.Inverse(pose.Orientation);
        List<(Vector3, double)> cuts = new();
        foreach (DrillCut cut in DrillAccess.Cuts(miner, collect: true))
        {
            if (cut.Radius is not { } radius) return null;
            cuts.Add((Vector3.Transform(WorldMath.Offset(pose.Position, cut.Transform.Position), toShip) - point, radius));
        }
        if (cuts.Count == 0) return null;
        return DrillArea.Of(cuts, nose, MiningScenario.CircleDegrees * Math.PI / 180);
    }

    private sealed record Resources(
        List<ThrusterGroup> Thrusters, List<NamedCount> OtherPower, ResourceTypeDefinition ElectricityType);

    /// <summary>From the resource parts of the blocks: what each thruster burns, and who can give power.</summary>
    private static Resources ReadResources(GridInfo miner)
    {
        Dictionary<ThrusterKind, (int Working, int Total)> thrusters = new();
        List<string> sources = new();
        ResourceTypeDefinition electricity = null;
        using Buffer<ResourceNodeData, Inline4<ResourceNodeData>> buffer =
            Keen.VRage.Library.Memory.Buffer.Inline4<ResourceNodeData>("LwAutoMiner");
        foreach (BlockInfo block in miner.Blocks)
        {
            ResourceContainerComponent store = ShipPower.Store(block);
            bool battery = store is ResourceContainerInventoryComponent &&
                           (store.ResourceType?.ToString()?.Contains(Electricity) ?? false);
            if (battery) electricity ??= store.ResourceType;
            bool hydrogen = false, gives = false;
            foreach (IResourceNode node in block.Entity.Components.OfType<IResourceNode>())
            {
                node.GetResources(buffer);
                foreach (ResourceNodeData data in buffer)
                {
                    string name = data.Resource?.ToString() ?? "";
                    if (data.IsConsumer) hydrogen |= name.Contains(HydrogenName);
                    else if (name.Contains(Electricity))
                    {
                        gives = true;
                        electricity ??= data.Resource;
                    }
                }
                buffer.Clear();
            }
            if (block.Entity.TryGet<ThrusterComponent>() != null)
            {
                ThrusterKind kind = hydrogen ? ThrusterKind.Hydrogen : ThrusterKind.Electric;
                (int working, int total) = thrusters.GetValueOrDefault(kind);
                thrusters[kind] = (working + (block.Block.Working ? 1 : 0), total + 1);
            }
            else if (gives && !battery) sources.Add(block.Name);
        }
        return new Resources(
            thrusters.OrderBy(t => t.Key).Select(t => new ThrusterGroup(t.Key, t.Value.Working, t.Value.Total)).ToList(),
            sources.GroupBy(n => n).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new NamedCount(g.Key, g.Count())).ToList(),
            electricity);
    }

    /// <summary>What the grid draws now, as the game's grid status has it, in kW.</summary>
    private static double? PowerDraw(GridInfo miner, ResourceTypeDefinition electricity)
    {
        ResourceDistributorComponent distributor = miner.Grid.Entity.TryGet<ResourceDistributorComponent>();
        ResourceDistributorComponent.ResourceStatistics? statistics =
            electricity == null ? null : distributor?.TryGetResourceStats(electricity.Name);
        return statistics is { } found ? found.Totals().Consumed : null;
    }

    /// <summary>For the log: what the tooltip's numbers were made from.</summary>
    public static string Describe(MinerFacts facts, GridInfo miner)
    {
        bool component = miner.Grid.Entity.Data.Has<GravityEffectData>();
        string grid = ShipAccess.TryAllThrust(miner.Grid, out ShipThrust thrust, out double mass)
            ? FormattableString.Invariant($"mass={mass:0} gridThrust={thrust}") : "thrust not readable";
        return FormattableString.Invariant(
            $"gravityData={(component ? "present" : "absent")} gravity={facts.Gravity:0.###} m/s2 minSpeed={facts.MinSpeed} {grid} powerDraw={facts.PowerDraw} flightPower={FlightPowerReader.Read(miner).Describe()} storageKg: {CargoStorage.Describe(miner)}");
    }
}
