using System;
using System.Collections.Generic;
using System.Diagnostics;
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
