using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// Log only: where the ore inside the trip's ore box (as it was at Start) lies around the drill line. Reads only bodies
/// already found; where they overlap, a cell can count twice.
/// </summary>
internal static class OreLeft
{
    /// <summary>What a line looked like at its drill start, to be set against the return: per miner.</summary>
    private sealed record Start(int Cells, double CargoKg, double Depth, DateTime At, IReadOnlyDictionary<string, double> Items);

    private static readonly Dictionary<string, Start> Starts = new();

    public static void Log(FlightContext context, DrillRun run, string moment)
    {
        try
        {
            Report(context, run, moment);
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{context.Tag} ORELEFT {moment} failed (log only, the flight goes on): {e}");
        }
    }

    private static void Report(FlightContext context, DrillRun run, string moment)
    {
        Stopwatch watch = Stopwatch.StartNew();
        Vector3D centre = context.Target.Position;
        Vector3D half = context.Target.BoxSize * 0.5;
        SortedDictionary<string, OreLeftTally> tallies = new(StringComparer.Ordinal);
        int bodies = 0;
        long cells = 0L;
        foreach (VoxelStorageComponentBase body in run.Bodies.Found.Where(VoxelAccess.IsOpen))
        {
            bodies++;
            cells += Count(body, centre, half, run, context.Line, tallies, OreBox.MaxCells - cells);
        }
        FlightLog.Info($"{context.Tag} ORELEFT {moment}: chosen={context.Target.Ore} depth={run.Depth:0.0} " +
                       $"planned={run.Plan.Length:0.0} boxSize=({half.X * 2:0},{half.Y * 2:0},{half.Z * 2:0}) bodies={bodies} " +
                       $"ores={tallies.Count} cellsRead={cells} ({watch.Elapsed.TotalMilliseconds:0.0} ms) " +
                       $"cargo={ShipAccess.ReadCargoLoad(context.Miner).CargoMass:0} kg");
        foreach ((string ore, OreLeftTally tally) in tallies)
            FlightLog.Info($"{context.Tag} ORELEFT {moment} {ore}: {tally.Describe()}");
        Trip(context, run, moment, tallies);
    }

    /// <summary>
    /// One line per drilled line with what the ore estimate needs: the cells of the chosen ore in its box before and
    /// after, and the cargo gained. The drill's cut speed and the voxels counted are in the YIELD RUN END line.
    /// </summary>
    private static void Trip(FlightContext context, DrillRun run, string moment, SortedDictionary<string, OreLeftTally> tallies)
    {
        string ore = context.Target.Ore;
        int cells = tallies.TryGetValue(ore, out OreLeftTally chosen) ? chosen.Cells : 0;
        double cargo = ShipAccess.ReadCargoLoad(context.Miner).CargoMass;
        if (moment == "at drill start")
        {
            Starts[context.Key] = new Start(cells, cargo, run.Depth, DateTime.UtcNow, CargoItems(context));
            return;
        }
        if (!Starts.Remove(context.Key, out Start start)) return;
        int gone = start.Cells - cells;
        double gain = cargo - start.CargoKg;
        string perCell = gone > 0 ? (gain / gone).ToString("0.0", CultureInfo.InvariantCulture) : "n/a";
        FlightLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"{context.Tag} ORETRIP {ore}: cellsAtStart={start.Cells} cellsAtReturn={cells} cellsGone={gone} " +
            $"cargoAtStartKg={start.CargoKg:0} cargoAtReturnKg={cargo:0} gainKg={gain:0} kgPerCellGone={perCell} " +
            $"depthFrom={start.Depth:0.0} depthTo={run.Depth:0.0} seconds={(DateTime.UtcNow - start.At).TotalSeconds:0} " +
            $"drills=[{run.Drills.Names}] (cut speed and voxels counted: YIELD RUN END)"));
        if (OreFactors.Learn(ore, run.Drills.Names, gone, gain))
            FlightLog.Info($"{context.Tag} OREFACTOR learned {ore} with [{OreFactors.Key(run.Drills.Names)}]: " +
                           $"{OreFactors.Per(ore, run.Drills.Names)?.ToString("0.0", CultureInfo.InvariantCulture) ?? "not enough cells yet"} kg/cell");
        FlightLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"{context.Tag} ORETRIP items gained (units): {TripItems.GainedItems(start.Items, CargoItems(context))}"));
    }

    /// <summary>All item amounts in the miner's storage blocks, mined or not, by short name.</summary>
    private static Dictionary<string, double> CargoItems(FlightContext context)
    {
        (SortedDictionary<string, double> mined, SortedDictionary<string, double> other) = MinedCargo.Read(context.Miner);
        Dictionary<string, double> all = new(mined, StringComparer.Ordinal);
        foreach ((string name, double amount) in other) all[name] = all.GetValueOrDefault(name) + amount;
        return all;
    }

    private static long Count(VoxelStorageComponentBase body, Vector3D centre, Vector3D half, DrillRun run, Vector3 line,
        SortedDictionary<string, OreLeftTally> tallies, long allowed)
    {
        Quaternion toShip = Quaternion.Inverse(run.Start.Orientation);
        long read = OreBox.Visit(body, centre, half, allowed, (name, world) =>
        {
            Vector3 offset = WorldMath.Offset(run.Origin, world);
            float depth = Vector3.Dot(offset, line);
            Vector3 side = Vector3.Transform(offset - line * depth, toShip);
            if (!tallies.TryGetValue(name, out OreLeftTally tally)) tallies.Add(name, tally = new OreLeftTally());
            tally.Add(depth, side.X, side.Y, run.Plan.Length);
        }, out bool hasData);
        if (read < 0) FlightLog.Warn($"ORELEFT: a body is not read: the box takes more than {allowed} data cells");
        return hasData ? read : 0;
    }
}
