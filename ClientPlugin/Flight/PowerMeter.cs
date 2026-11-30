using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Memory;

namespace ClientPlugin.Flight;

/// <summary>
/// Power use of a flight, for the log: read from each block the way the game's grid status reads it, on every update
/// because a thruster draws only while it fires. A POWER line per state, per trip and for the flight, and a POWERDATA
/// line every second. Read only, and never a reason to stop a flight.
/// </summary>
internal sealed class PowerMeter
{
    private const string Electricity = "Electricity";
    private const string HydrogenName = "Hydrogen";
    private const double DataInterval = 1;

    private readonly CostMeter cost = new();
    private readonly PowerTally flight = new();
    private readonly List<(string State, PowerTally Tally)> trip = new();
    private PowerTally state, second = new(), tripTotal = new();
    private string stateName;
    private PowerSample previous;
    private ResourceTypeDefinition electricity;
    private int trips;
    private bool broken, listed;

    public void Tick(FlightContext context, string name, double dt)
    {
        if (broken) return;
        try
        {
            Stopwatch watch = Stopwatch.StartNew();
            PowerSample sample = Read(context);
            cost.Add(watch.Elapsed);
            if (name != stateName)
            {
                EndState(context.Tag);
                // The trip ends in the dock; the wait there is not part of it.
                if (name == nameof(FlightState.WaitUnload)) EndTrip(context.Tag);
                stateName = name;
                state = new PowerTally();
            }
            state.Add(sample, previous, dt);
            second.Add(sample, previous, dt);
            flight.Add(sample, previous, dt);
            if (name != nameof(FlightState.WaitUnload)) tripTotal.Add(sample, previous, dt);
            previous = sample;
            if (second.Seconds < DataInterval) return;
            double mass = ShipAccess.TryAllThrust(context.Grid, out _, out double total) ? total : 0;
            FlightLog.Sample(FormattableString.Invariant(
                $"{context.Tag} POWERDATA state={name} mass={mass:0} speed={sample.Speed:0.000} drills={context.Drill?.Drills.Describe() ?? "-"} {second.Describe()}"));
            second = new PowerTally();
        }
        catch (Exception e)
        {
            broken = true;
            FlightLog.Warn($"{context.Tag} POWER reading stopped, the flight goes on: {e}");
        }
    }

    public void End(string tag)
    {
        EndState(tag);
        EndTrip(tag);
        if (flight.Seconds > 0) FlightLog.Info($"{tag} POWER flight total: {flight.Describe()}");
        FlightLog.Info($"{tag} COST power reading: {cost.Describe()}");
    }

    private void EndState(string tag)
    {
        if (state == null) return;
        FlightLog.Info($"{tag} POWER state={stateName}: {state.Describe()}");
        if (stateName != nameof(FlightState.WaitUnload)) trip.Add((stateName, state));
        state = null;
    }

    private void EndTrip(string tag)
    {
        if (trip.Count == 0) return;
        trips++;
        IEnumerable<string> perState = trip.GroupBy(t => t.State).Select(g => FormattableString.Invariant(
            $"{g.Key}: {g.Sum(t => t.Tally.Seconds):0.0} s, charge used {g.Sum(t => t.Tally.ChargeUsed):0.#####}"));
        FlightLog.Info($"{tag} POWER trip {trips} states: {string.Join(" | ", perState)}");
        FlightLog.Info($"{tag} POWER trip {trips} total: {tripTotal.Describe()}");
        trip.Clear();
        tripTotal = new PowerTally();
    }

    private PowerSample Read(FlightContext context)
    {
        PowerReading reading = new(listed ? null : new List<string>());
        using Buffer<ResourceNodeData, Inline4<ResourceNodeData>> buffer =
            Keen.VRage.Library.Memory.Buffer.Inline4<ResourceNodeData>("LwAutoMiner");
        foreach (BlockInfo block in context.Miner.Blocks)
        {
            string resource = reading.AddStore(block);
            foreach (IResourceNode node in block.Entity.Components.OfType<IResourceNode>())
            {
                node.GetResources(buffer);
                foreach (ResourceNodeData data in buffer) reading.AddFlow(block, resource, data);
                buffer.Clear();
            }
        }
        electricity ??= reading.Electricity;

        ResourceDistributorComponent distributor = context.Grid.Entity.TryGet<ResourceDistributorComponent>();
        ResourceDistributorComponent.ResourceStatistics? stats =
            electricity == null ? null : distributor?.TryGetResourceStats(electricity.Name);
        (double Available, double Consumed)? grid = stats is { } found ? found.Totals() : null;
        if (reading.Nodes != null) ListUnits(context.Tag, reading, grid);
        return reading.Sample(grid?.Consumed, ShipAccess.Velocity(context.Grid).Length());
    }

    /// <summary>Once in a flight: the units and every resource part of the ship.</summary>
    private void ListUnits(string tag, PowerReading reading, (double Available, double Consumed)? grid)
    {
        listed = true;
        string statistics = grid is { } g
            ? FormattableString.Invariant($"available={g.Available:0.#####} consumed={g.Consumed:0.#####}")
            : "not readable";
        FlightLog.Info(FormattableString.Invariant(
            $"{tag} POWER units: flow={electricity?.FlowRateUnits} storage={electricity?.StorageUnits} batteries {reading.Battery.Now:0.####} of {reading.Battery.Max:0.####}, hydrogen {reading.Hydrogen.Now:0.##} of {reading.Hydrogen.Max:0.##}, grid statistics {statistics}"));
        foreach (string line in reading.Nodes)
            FlightLog.Info($"{tag} POWER node {line}");
    }

    /// <summary>What the blocks of a ship hold, draw and give at one moment.</summary>
    private sealed class PowerReading(List<string> nodes)
    {
        private readonly Dictionary<string, double> consumers = new(StringComparer.Ordinal);
        private double batteryOut, batteryIn, sources, hydrogenDraw;

        /// <summary>Every resource part as text; null when the list is not wanted.</summary>
        public List<string> Nodes { get; } = nodes;

        public Charge Battery { get; private set; }
        public Charge Hydrogen { get; private set; }

        /// <summary>The resource of the first battery; null when there is none.</summary>
        public ResourceTypeDefinition Electricity { get; private set; }

        /// <summary>Adds what the block holds. The result is the resource it stores; null when it stores none.</summary>
        public string AddStore(BlockInfo block)
        {
            ResourceContainerComponent store = ShipPower.Store(block);
            string resource = store?.ResourceType?.ToString();
            if (resource == null) return null;
            if (resource.Contains(PowerMeter.Electricity))
            {
                Electricity ??= store.ResourceType;
                Battery = Sum(Battery, store.ReadCharge());
            }
            else if (resource.Contains(HydrogenName)) Hydrogen = Sum(Hydrogen, store.ReadCharge());
            return resource;
        }

        public void AddFlow(BlockInfo block, string stored, in ResourceNodeData data)
        {
            string name = data.Resource?.ToString() ?? "?";
            NodeFlow flow = data.Flow();
            Nodes?.Add(FormattableString.Invariant(
                $"'{block.Name}' {Kind(block)} {name} {(data.IsConsumer ? "consumes" : "produces")} now={flow.Now:0.#####} allowedMax={flow.AllowedMax:0.#####} blockMax={flow.BlockMax:0.#####}"));
            if (!name.Contains(PowerMeter.Electricity))
            {
                if (data.IsConsumer && name.Contains(HydrogenName) && !(stored?.Contains(HydrogenName) ?? false))
                    hydrogenDraw += flow.Now;
            }
            else if (stored?.Contains(PowerMeter.Electricity) ?? false)
            {
                if (data.IsConsumer) batteryIn += flow.Now;
                else batteryOut += flow.Now;
            }
            else if (!data.IsConsumer) sources += flow.Now;
            else
            {
                string group = Kind(block) + " '" + block.Name + "'";
                consumers[group] = consumers.GetValueOrDefault(group) + flow.Now;
            }
        }

        public PowerSample Sample(double? gridConsumed, double speed) =>
            new(consumers, batteryOut, batteryIn, sources, gridConsumed, Battery.Now, Battery.Max, Hydrogen.Now,
                Hydrogen.Max, hydrogenDraw, speed);

        private static Charge Sum(Charge a, Charge b) => new(a.Now + b.Now, a.Max + b.Max);
    }

    private static string Kind(BlockInfo block) =>
        block.Entity.TryGet<ThrusterComponent>() != null ? "thruster" :
        block.Entity.TryGet<DrillComponent>() != null ? "drill" :
        block.Entity.TryGet<GyroscopeComponent>() != null ? "gyro" : "other";
}
