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
    /// <summary>A bigger box than this (data cells over all bodies read) is not read: it would stall the game.</summary>
    private const long MaxCells = 6_000_000;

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
        var watch = Stopwatch.StartNew();
        var centre = context.Target.Position;
        var half = context.Target.BoxSize * 0.5;
        var tallies = new SortedDictionary<string, OreLeftTally>(StringComparer.Ordinal);
        var bodies = 0;
        var cells = 0L;
        foreach (var body in run.Bodies.Found.Where(VoxelAccess.IsOpen))
        {
            bodies++;
            cells += Count(body, centre, half, run, context.Line, tallies, MaxCells - cells);
        }
        FlightLog.Info($"{context.Tag} ORELEFT {moment}: chosen={context.Target.Ore} depth={run.Depth:0.0} " +
                       $"planned={run.Plan.Length:0.0} boxSize=({half.X * 2:0},{half.Y * 2:0},{half.Z * 2:0}) bodies={bodies} " +
                       $"ores={tallies.Count} cellsRead={cells} ({watch.Elapsed.TotalMilliseconds:0.0} ms)");
        foreach (var (ore, tally) in tallies)
            FlightLog.Info($"{context.Tag} ORELEFT {moment} {ore}: {tally.Describe()}");
    }

    private static long Count(VoxelStorageComponentBase body, Vector3D centre, Vector3D half, DrillRun run, Vector3 line,
        SortedDictionary<string, OreLeftTally> tallies, long allowed)
    {
        var lod = VoxelMap.LodFor(body.VoxelSize);
        var scale = 1 << lod;
        var transform = body.ComputeCenteredTransform();

        // The box is on the world axes and the data on the asteroid's: read the cells around its eight corners.
        var low = new Vector3D(double.MaxValue, double.MaxValue, double.MaxValue);
        var high = new Vector3D(double.MinValue, double.MinValue, double.MinValue);
        for (var corner = 0; corner < 8; corner++)
        {
            var point = centre + new Vector3D((corner & 1) == 0 ? -half.X : half.X, (corner & 2) == 0 ? -half.Y : half.Y,
                (corner & 4) == 0 ? -half.Z : half.Z);
            var cells = VoxelAccess.ToCells(body, point) / scale;
            low = Vector3D.Min(low, cells);
            high = Vector3D.Max(high, cells);
        }
        var min = new Vector3I((int)Math.Floor(low.X), (int)Math.Floor(low.Y), (int)Math.Floor(low.Z));
        var max = new Vector3I((int)Math.Ceiling(high.X), (int)Math.Ceiling(high.Y), (int)Math.Ceiling(high.Z));
        var size = (long)(max.X - min.X + 1) * (max.Y - min.Y + 1) * (max.Z - min.Z + 1);
        if (size > allowed)
        {
            FlightLog.Warn($"ORELEFT: a body is not read: {size} data cells, only {allowed} allowed");
            return 0;
        }
        var data = VoxelAccess.Read(body, lod, min, max);
        if (data == null) return 0;

        var toShip = Quaternion.Inverse(run.Start.Orientation);
        var names = new Dictionary<int, string>();
        var index = 0;
        for (var z = 0; z < data.Size.Z; z++)
        for (var y = 0; y < data.Size.Y; y++)
        for (var x = 0; x < data.Size.X; x++)
        {
            var code = data.Codes[index++];
            if (code == 0) continue;
            if (!names.TryGetValue(code, out var name))
            {
                var material = VoxelAccess.MaterialName((byte)(code - 1));
                names.Add(code, name = OreNames.IsOre(material) ? material : null);
            }
            if (name == null) continue;
            var cell = new Vector3D(data.Min.X + x, data.Min.Y + y, data.Min.Z + z) * (scale * (double)body.VoxelSize);
            var world = transform.Position + Vector3D.Transform(cell, transform.Orientation);
            var inBox = world - centre;
            if (Math.Abs(inBox.X) > half.X || Math.Abs(inBox.Y) > half.Y || Math.Abs(inBox.Z) > half.Z) continue;

            var offset = (Vector3)(world - run.Origin);
            var depth = Vector3.Dot(offset, line);
            var side = Vector3.Transform(offset - line * depth, toShip);
            if (!tallies.TryGetValue(name, out var tally)) tallies.Add(name, tally = new OreLeftTally());
            tally.Add(depth, side.X, side.Y, run.Plan.Length);
        }
        return size;
    }
}
