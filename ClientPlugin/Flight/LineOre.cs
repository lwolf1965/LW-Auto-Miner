using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// The nearest ore the collect cuts can reach on the rest of the line. <c>Known</c> false: no asteroid data or no cut
/// could be read. <c>Ahead</c> null: none up to the end of the line.
/// </summary>
internal readonly record struct LineOreReport(bool Known, double? Ahead, string Ore)
{
    public string Describe() => !Known ? "no asteroid data" :
        Ahead is { } ahead ? $"{Ore} {ahead:0.0} m ahead of the ship's position" : "none up to the end of the line";
}

/// <summary>The check of a drilling state: is there still ore on the line for the collect cuts.</summary>
internal sealed class LineOreWatch
{
    private readonly FlightContext context;
    private readonly LineOreRule rule = new();
    private readonly CostMeter cost = new();
    private LineOreReport? last;

    public LineOreWatch(FlightContext context) => this.context = context;

    public string Describe() => $"line ore: {last?.Describe() ?? "not checked yet"}";

    /// <summary>True: the line is over and is marked as used up. The reason goes to the flight log.</summary>
    public bool Over(DrillRun run, double dt)
    {
        if (!rule.Due(dt)) return false;
        Stopwatch watch = Stopwatch.StartNew();
        LineOreReport report = LineOre.Look(context, run);
        cost.Add(watch.Elapsed);
        last = report;
        bool over = rule.Over(report.Known, report.Ahead != null);
        if (!over)
        {
            if (rule.EmptyLooks > 0)
                FlightLog.Info($"{context.Tag} LINEORE none seen at depth={run.Depth:0.000}, looking again");
            return false;
        }
        run.LineUsedUp = true;
        FlightLog.Info($"{context.Tag} LINEORE no ore the collect cuts can reach from depth={run.Depth:0.000} to " +
                       $"the end of the line at {run.Plan.Length:0.000}: drilling is over");
        FlightLog.Info($"{context.Tag} COST line ore check: {cost.Describe()}");
        return true;
    }
}

/// <summary>
/// The space the collect cuts pass over along one line, read from the asteroid data in pieces. Positions along the line
/// are metres from <c>origin</c>. Read only.
/// </summary>
internal sealed class LineSweep
{
    public const double PieceMetres = 10;

    private readonly record struct Cut(IReadOnlyList<Vector3> Across, double Along, double Radius);

    /// <summary>A cut in cells; From and To are along the line.</summary>
    private readonly record struct CellShape(IReadOnlyList<Vector3D> Across, double Radius, double From, double To);

    private readonly Vector3D origin;
    private readonly Vector3D line;
    private readonly List<Cut> cuts;
    private readonly double travel;

    private LineSweep(Vector3D origin, Vector3D line, List<Cut> cuts, double travel) =>
        (this.origin, this.line, this.cuts, this.travel) = (origin, line, cuts, travel);

    /// <summary>
    /// For a ship that starts at <paramref name="origin"/> and moves <paramref name="travel"/> metres along
    /// <paramref name="line"/>, straight at <paramref name="straight"/> or circling its nose.
    /// </summary>
    public static LineSweep Make(IReadOnlyList<DrillBall> balls, Quaternion straight, Vector3 noseAxis, Vector3 line,
        Vector3D origin, double travel)
    {
        List<Cut> cuts = new();
        foreach (DrillBall ball in balls)
        {
            List<(Vector3 Across, double Along)> places = CollectSweep.Places(ball.Local, straight, noseAxis, line,
                MiningScenario.CircleDegrees * Math.PI / 180).ToList();
            // The circle moves a cut along the line by very little: the straight place counts for all.
            cuts.Add(new Cut(places.Select(p => p.Across).ToList(), places[0].Along, ball.Radius));
        }
        return new LineSweep(origin, (Vector3D)line, cuts, travel);
    }

    /// <summary>From where the cuts are at the start to where they end.</summary>
    public double From => cuts.Min(c => c.Along);
    public double To => travel + cuts.Max(c => c.Along + c.Radius);

    /// <summary>
    /// The ore cells that a cut passes over between <paramref name="start"/> and <paramref name="end"/>, each counted
    /// once, and the nearest of them.
    /// </summary>
    public (int Cells, (double Along, string Ore)? Nearest) Piece(IEnumerable<VoxelStorageComponentBase> bodies,
        double start, double end)
    {
        int cells = 0;
        (double Along, string Ore)? nearest = null;
        foreach (VoxelStorageComponentBase body in bodies) Read(body, start, end, ref cells, ref nearest);
        return (cells, nearest);
    }

    private void Read(VoxelStorageComponentBase body, double start, double end, ref int cells,
        ref (double Along, string Ore)? nearest)
    {
        double first = Math.Max(start, From);
        double last = Math.Min(end, To);
        if (first >= last) return;

        VoxelView view = new(body);
        Vector3D zero = view.ToCells(origin);
        Vector3D oneMetre = view.ToCells(origin + line) - zero;
        double perMetre = oneMetre.Length();
        List<CellShape> shapes = Shapes(view, first, last, perMetre);
        VoxelBlock data = view.Read(Box(view, first, last));
        if (data == null) return;

        Vector3D unit = oneMetre / perMetre;
        foreach ((int code, Vector3D point) in data.Solid())
        {
            string name = VoxelAccess.MaterialOfCode(code);
            if (!OreNames.IsOre(name)) continue;
            if (Passed(shapes, point, zero, unit) is not { } along) continue;
            cells++;
            double metres = along / perMetre;
            if (nearest == null || metres < nearest.Value.Along) nearest = (metres, name);
        }
    }

    /// <summary>The cuts in the cells of one body, for the piece from first to last.</summary>
    private List<CellShape> Shapes(VoxelView view, double first, double last, double perMetre)
    {
        float cell = view.CellMetres;
        Vector3D zero = view.ToCells(origin);
        return cuts.Select(c => new CellShape(
            c.Across.Select(a => view.ToCells(origin + a) - zero).ToList(),
            c.Radius / cell,
            Math.Max(first, c.Along) * perMetre,
            Math.Min(last, travel + c.Along + c.Radius) * perMetre)).ToList();
    }

    private CellBox Box(VoxelView view, double first, double last)
    {
        double reach = cuts.Max(c => c.Radius + c.Across.Max(a => a.Length())) / view.CellMetres;
        return CellBox.Around(view.ToCells(origin + line * first), view.ToCells(origin + line * last), reach);
    }

    /// <summary>How far along the line the first cut passes over the point; null if none does.</summary>
    private static double? Passed(List<CellShape> shapes, Vector3D point, Vector3D zero, Vector3D unit)
    {
        foreach (CellShape shape in shapes)
        {
            if (shape.From >= shape.To) continue;
            double? along = CollectSweep.Along(point, zero, unit, shape.Across, shape.Radius, shape.From, shape.To);
            if (along != null) return along;
        }
        return null;
    }
}

/// <summary>Looks along the rest of the line, nearest piece first, and stops at the first ore. Read only.</summary>
internal static class LineOre
{
    public static LineOreReport Look(FlightContext context, DrillRun run)
    {
        IReadOnlyList<DrillBall> balls = Ship.Of(context.Miner).Drills.Balls(DrillMode.Collect);
        List<VoxelStorageComponentBase> bodies = run.Bodies.Found.Where(VoxelAccess.IsOpen).ToList();
        if (balls == null || bodies.Count == 0) return new LineOreReport(false, null, null);

        double depth = run.Depth;
        Vector3D onLine = run.PointAt(depth);
        LineSweep sweep = LineSweep.Make(balls, run.Start.Orientation, context.Plan.Nose, context.Line, onLine,
            run.Plan.Length - depth);
        for (double start = sweep.From; start < sweep.To; start += LineSweep.PieceMetres)
        {
            if (sweep.Piece(bodies, start, start + LineSweep.PieceMetres).Nearest is { } hit)
                return new LineOreReport(true, hit.Along, hit.Ore);
        }
        return new LineOreReport(true, null, null);
    }
}
