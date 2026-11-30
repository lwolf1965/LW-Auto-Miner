using System.Collections.Generic;
using System.Linq;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;

namespace ClientPlugin.Flight;

/// <summary>The flights, one per miner. Server update thread only.</summary>
internal sealed class Fleet : ITraffic
{
    private readonly Dictionary<string, MinerFlight> flights = new();

    /// <summary>A copy, so that a flight can be dropped while they are gone through.</summary>
    public List<MinerFlight> All => flights.Values.ToList();

    public int Count => flights.Count;

    public bool AnyActive => flights.Values.Any(f => f.Active);

    public void Add(MinerFlight flight) => flights[flight.Key] = flight;

    public void Remove(MinerFlight flight) => flights.Remove(flight.Key);

    public void Clear() => flights.Clear();

    /// <summary>The running flight of the miner with this key, or null.</summary>
    public MinerFlight ActiveOf(string key) => flights.TryGetValue(key, out MinerFlight flight) && flight.Active ? flight : null;

    public MinerFlight ActiveOn(CubeGridComponent grid) => flights.Values.FirstOrDefault(f => f.Active && f.Grid == grid);

    public IEnumerable<Claim> ClaimsExcept(string key) =>
        flights.Values.Where(f => f.Active && f.Key != key).Select(f => f.Claim()).Where(c => c != null);

    public IReadOnlyList<(string Name, OreTarget Target)> TargetsExcept(string key) =>
        flights.Values.Where(f => f.Active && f.Key != key).Select(f => (f.Name, f.Target)).ToList();
}
