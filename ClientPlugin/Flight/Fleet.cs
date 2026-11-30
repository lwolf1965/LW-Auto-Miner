using System.Collections.Generic;
using System.Linq;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;

namespace ClientPlugin.Flight;

/// <summary>The flights, one per miner tag. Server update thread only.</summary>
internal sealed class Fleet : ITraffic
{
    private readonly Dictionary<string, MinerFlight> flights = new();

    /// <summary>A copy, so that a flight can be dropped while they are gone through.</summary>
    public List<MinerFlight> All => flights.Values.ToList();

    public int Count => flights.Count;

    public bool AnyActive => flights.Values.Any(f => f.Active);

    public void Add(MinerFlight flight) => flights[flight.Tag] = flight;

    public void Remove(MinerFlight flight) => flights.Remove(flight.Tag);

    public void Clear() => flights.Clear();

    /// <summary>The running flight of the miner with this tag, or null.</summary>
    public MinerFlight ActiveOf(string tag) => flights.TryGetValue(tag, out MinerFlight flight) && flight.Active ? flight : null;

    public MinerFlight ActiveOn(CubeGridComponent grid) => flights.Values.FirstOrDefault(f => f.Active && f.Grid == grid);

    public IEnumerable<Claim> ClaimsExcept(string tag) =>
        flights.Values.Where(f => f.Active && f.Tag != tag).Select(f => f.Claim()).Where(c => c != null);

    public IReadOnlyList<(string Name, OreTarget Target)> TargetsExcept(string tag) =>
        flights.Values.Where(f => f.Active && f.Tag != tag).Select(f => (f.Name, f.Target)).ToList();
}
