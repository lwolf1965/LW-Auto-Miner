using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

// The saved flight (no game objects). To extend: add a field or a section; old files read it as its default. A change
// that old code would read wrongly needs a higher SaveFormat.Version. Version 2: places are measured at the ship point
// and no longer at the grid origin, so a record without the point (version 1) is left out.

internal sealed record SavedVector(double X, double Y, double Z)
{
    public static SavedVector From(Vector3 v) => new(v.X, v.Y, v.Z);
    public static SavedVector From(Vector3D v) => new(v.X, v.Y, v.Z);
    public Vector3 ToVector3() => new((float)X, (float)Y, (float)Z);
    public Vector3D ToVector3D() => new(X, Y, Z);
}

internal sealed record SavedRotation(float X, float Y, float Z, float W)
{
    public static SavedRotation From(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
    public Quaternion ToQuaternion() => new(X, Y, Z, W);
}

internal sealed record SavedPose(SavedVector Position, SavedRotation Orientation)
{
    public static SavedPose From(in Pose pose) => new(SavedVector.From(pose.Position), SavedRotation.From(pose.Orientation));
    public Pose ToPose() => new(Position.ToVector3D(), Orientation.ToQuaternion());
}

/// <summary>The dock relative to the mother ship and the ship axes found at Start.</summary>
internal sealed record SavedDock(
    SavedVector PivotInMother, SavedRotation OrientationInMother, SavedVector PivotInShip, SavedVector OutAxis,
    SavedVector BoxCentreInShip, string AxisName, SavedVector Nose, string NoseName, SavedVector ShipPoint = null)
{
    public static SavedDock From(DockPose home, string axisName, Vector3 nose, string noseName, Vector3 shipPoint) =>
        new(SavedVector.From(home.PivotInMother), SavedRotation.From(home.OrientationInMother),
            SavedVector.From(home.PivotInShip), SavedVector.From(home.OutAxis), SavedVector.From(home.BoxCentreInShip),
            axisName, SavedVector.From(nose), noseName, SavedVector.From(shipPoint));

    public DockPose ToDockPose() =>
        new(PivotInMother.ToVector3(), OrientationInMother.ToQuaternion(), PivotInShip.ToVector3(), OutAxis.ToVector3(),
            BoxCentreInShip.ToVector3());
}

internal sealed record SavedTarget(string Ore, string Label, SavedVector Position, SavedVector BoxSize, string Source,
    bool FromMother = false);

internal sealed record SavedCollectEntry(double Depth, SavedVector Shift);

/// <summary>One drilling: what the way back needs. Not saved: the escape counters, which only matter going forward.</summary>
internal sealed record SavedDrill(
    double BoxNear, double BoxFar, double CollectReach, double Length, SavedPose Start, SavedVector Line,
    double? RockAhead, SavedVector LineShift, SavedCollectEntry CollectEntry, string StuckText,
    SavedVector SideShift = null);

/// <summary>One miner at one world save.</summary>
internal sealed record SavedFlight
{
    public string MinerTag { get; init; }
    public string MinerName { get; init; }
    public string MotherName { get; init; }
    /// <summary>The mother ship's grid id (4 Dec): the name may be used twice; null in older records.</summary>
    public string MotherId { get; init; }
    /// <summary>The way out, as points in the mother ship's axes (4 Dec): the way back when the straight way is blocked.</summary>
    public List<SavedVector> Way { get; init; }
    public DateTime SavedAt { get; init; }
    /// <summary>For the log: what made the record.</summary>
    public string Why { get; init; }
    public FlightState State { get; init; }
    public bool CargoFull { get; init; }
    public int Trip { get; init; }
    public DoneReason DoneReason { get; init; }
    /// <summary>What the miner did when the record was made (0.1.2.0); old records read Mining.</summary>
    public FlightJob Job { get; init; }
    public JobReason JobReason { get; init; }
    /// <summary>The miner in the world when the record was made: how it is found again after a load.</summary>
    public SavedPose Ship { get; init; }
    public SavedDock Dock { get; init; }
    public SavedTarget Target { get; init; }
    /// <summary>Drills down in gravity: the way home is the level one.</summary>
    public bool Level { get; init; }
    /// <summary>Null before the drilling began.</summary>
    public SavedDrill Drill { get; init; }

    /// <summary>All that a return needs is there.</summary>
    [JsonIgnore]
    public bool Complete =>
        MinerTag != null && MinerName != null && MotherName != null &&
        Ship is { Position: not null, Orientation: not null } &&
        Dock is { PivotInMother: not null, OrientationInMother: not null, PivotInShip: not null, OutAxis: not null,
            BoxCentreInShip: not null, Nose: not null, ShipPoint: not null } &&
        Target is { Ore: not null, Position: not null, BoxSize: not null } &&
        (Drill == null || Drill is { Start: { Position: not null, Orientation: not null }, Line: not null, LineShift: not null });
}

internal sealed record SaveDocument(int Version, List<SavedFlight> Flights);

internal static class SaveFormat
{
    public const int Version = 2;
    /// <summary>Records kept per miner, the newest: an older world save may be loaded.</summary>
    public const int KeptPerMiner = 20;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() } // names, so that a new state in the list moves nothing
    };

    public static string Write(IReadOnlyList<SavedFlight> flights) =>
        JsonSerializer.Serialize(new SaveDocument(Version, flights.ToList()), Options);

    /// <summary>
    /// False with the reason: not readable, or written by a newer format. Records that lack something are left out.
    /// </summary>
    public static bool TryRead(string text, out List<SavedFlight> flights, out string problem)
    {
        flights = new List<SavedFlight>();
        problem = null;
        try
        {
            SaveDocument document = JsonSerializer.Deserialize<SaveDocument>(text, Options);
            if (document?.Flights == null) problem = "no flight list";
            else if (document.Version > Version) problem = $"format version {document.Version}, this build reads {Version}";
            else flights = document.Flights.Where(f => f is { Complete: true }).Select(Current).ToList();
        }
        catch (JsonException e)
        {
            problem = e.Message;
        }
        return problem == null;
    }

    /// <summary>A record written with an old state name gets the new one (TunnelEntry is TunnelFlight since 0.1.2.0).</summary>
    private static SavedFlight Current(SavedFlight flight) =>
        flight.State == FlightState.TunnelEntry ? flight with { State = FlightState.TunnelFlight } : flight;

    /// <summary>
    /// The list with the record added and each miner (its tag at one mother ship) cut to the newest
    /// <see cref="KeptPerMiner"/>.
    /// </summary>
    public static List<SavedFlight> AddLive(IEnumerable<SavedFlight> flights, SavedFlight added, int kept) =>
        flights.Append(added)
            .GroupBy(f => (f.MinerTag, f.MotherName))
            .SelectMany(g => g.TakeLast(kept))
            .ToList();

    public static List<SavedFlight> Add(IEnumerable<SavedFlight> flights, SavedFlight added) =>
        flights.Append(added)
            .GroupBy(f => (f.MinerTag, f.MotherName))
            .SelectMany(g => g.TakeLast(KeptPerMiner))
            .ToList();
}
