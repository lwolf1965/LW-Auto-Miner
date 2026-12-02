using System.Collections.Generic;

namespace ClientPlugin.Flight;

internal enum ThrusterKind { Electric, Hydrogen }

internal readonly record struct ThrusterGroup(ThrusterKind Kind, int Working, int Total);

/// <summary>Working blocks of all of one sort.</summary>
internal readonly record struct BlockCount(int Working, int Total);

internal readonly record struct NamedCount(string Name, int Count);

/// <summary>
/// What is known about one miner, for the tooltip on its name. Masses in kg, thrust in newtons, gravity in m/s²,
/// lengths in metres, power in kW. A null value cannot be read and is not shown.
/// </summary>
internal sealed record MinerFacts
{
    /// <summary>The weight without cargo; batteries, reactors and so on are in it.</summary>
    public double? ShipMass { get; init; }
    public double Cargo { get; init; }
    public double? CargoLimit { get; init; }
    public double Storage { get; init; }

    public bool DrillDirectionClear { get; init; }
    /// <summary>
    /// Thrust seen along the drills: Forward is ahead of the drills, the other sides as in <see cref="ParallelLine"/>.
    /// Null while thrust cannot be read or the drill direction is unclear.
    /// </summary>
    public ShipThrust? Thrust { get; init; }
    /// <summary>The thrust directions the ship lacks, as seen along the drills.</summary>
    public IReadOnlyList<ShipDirection> MissingThrust { get; init; } = new List<ShipDirection>();
    /// <summary>
    /// The downward direction as seen along the drills, where the ship may be without it (gravity with air); weak or
    /// missing thrust there is not a fault.
    /// </summary>
    public ShipDirection? MayMiss { get; init; }
    /// <summary>The game's thrust cut-off speed; the cargo limit in space comes from it.</summary>
    public double? MinSpeed { get; init; }
    /// <summary>Gravity at the ship now; 0 in space.</summary>
    public double? Gravity { get; init; }

    public IReadOnlyList<ThrusterGroup> Thrusters { get; init; } = new List<ThrusterGroup>();
    public BlockCount Gyroscopes { get; init; }
    /// <summary>From 0 to 1.</summary>
    public double? Battery { get; init; }
    public double? Hydrogen { get; init; }
    /// <summary>Blocks other than batteries that can give power. Null while they cannot be read.</summary>
    public IReadOnlyList<NamedCount> OtherPower { get; init; }
    public double? PowerDraw { get; init; }
    public FlightPower? FlightPower { get; init; }

    public BlockCount Drills { get; init; }
    public DrillArea? DrillArea { get; init; }
    public bool HasOreDetector { get; init; }
    /// <summary>The largest range of the ore detectors.</summary>
    public double? DetectorRange { get; init; }

    public bool HasAntenna { get; init; }
    /// <summary>The names of the tagged mother ships; normally one.</summary>
    public IReadOnlyList<string> Mothers { get; init; } = new List<string>();
}
