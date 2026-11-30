using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClientPlugin.Record;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>The line at one place of the grid.</summary>
/// <param name="Point">Where its drilling starts.</param>
internal sealed record LineCandidate(LinePlace Place, SavePoint Point);

/// <summary>
/// Counts the ore on the lines at all places that wait, one piece of one line after another, a few milliseconds per
/// call, so that no update is held up. The ship stands still meanwhile. Read only.
/// </summary>
internal sealed class LineSearch
{
    private readonly FlightContext context;
    private readonly IReadOnlyList<DrillBall> balls;
    private readonly List<VoxelStorageComponentBase> bodies;
    private readonly Queue<LineCandidate> waiting = new();
    private readonly List<(LineCandidate Line, int Cells)> done = new();
    private readonly CostMeter cost = new();
    private LineCandidate current;
    private LineSweep sweep;
    private double next;
    private int cells;

    private LineSearch(FlightContext context, IReadOnlyList<DrillBall> balls, List<VoxelStorageComponentBase> bodies)
    {
        this.context = context;
        this.balls = balls;
        this.bodies = bodies;
    }

    private LineBook Book => context.Lines;

    /// <summary>Null, with the reason in the log, when the drills or the asteroid cannot be read.</summary>
    public static LineSearch Begin(FlightContext context)
    {
        LineSearch search = Make(context, context.Drill);
        if (search == null) return null;
        search.Queue(search.Book.Array.Waiting);
        FlightLog.Info($"{context.Tag} ARRAY count before the next line: {search.waiting.Count} places wait");
        return search;
    }

    /// <summary>
    /// Log only, at the first drill start: what every place holds before anything is drilled. The ship waits for it, at
    /// most <see cref="MiningScenario.FirstCountMilliseconds"/>.
    /// </summary>
    public static void LogFirstCount(FlightContext context, DrillRun run)
    {
        try
        {
            LineSearch search = Make(context, run);
            if (search == null) return;
            LineArray array = search.Book.Array;
            search.Queue(array.All.Select(s => s.Place).OrderBy(p => array.Distance(LinePlace.First, p)));
            Stopwatch watch = Stopwatch.StartNew();
            bool all = false;
            while (!all && watch.Elapsed.TotalMilliseconds < MiningScenario.FirstCountMilliseconds) all = search.Step();
            foreach ((LineCandidate line, int found) in search.done) array.Remember(line.Place, found);
            search.LogMap($"first count{(all ? "" : $", NOT complete: {search.done.Count} of {array.All.Count} places")}");
            FlightLog.Info($"{context.Tag} ARRAY first count: sum over all places " +
                           $"{search.done.Sum(d => d.Cells)}; places overlap, so a cell can count in several");
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{context.Tag} ARRAY first count failed (log only, the flight goes on): {e}");
        }
    }

    /// <summary>A search with the array of the deposit, which is built here the first time.</summary>
    private static LineSearch Make(FlightContext context, DrillRun run)
    {
        IReadOnlyList<DrillBall> balls = Ship.Of(context.Miner).Drills.Balls(DrillMode.Collect);
        List<VoxelStorageComponentBase> bodies = run.Bodies.Found.Where(VoxelAccess.IsOpen).ToList();
        if (balls == null || bodies.Count == 0)
        {
            FlightLog.Warn($"{context.Tag} ARRAY not possible: " +
                           (balls == null ? "the drill cuts cannot be read" : "no asteroid data"));
            return null;
        }
        LineSearch search = new(context, balls, bodies);
        if (context.Lines.Array == null) context.Lines.Use(search.BuildArray());
        return search;
    }

    /// <summary>All places of the grid whose line crosses the ore box.</summary>
    private LineArray BuildArray()
    {
        DrillArea area = DrillArea.Of(balls.Select(b => (b.Local, b.Radius)), context.Plan.Nose,
            MiningScenario.CircleDegrees * Math.PI / 180);
        double stepRight = ParallelLine.Distance(LineSide.Right, area, context.Settings.SpacingShare);
        double stepUp = ParallelLine.Distance(LineSide.Up, area, context.Settings.SpacingShare);

        // No line farther from the first one than this can cross the box.
        SavePoint first = Book.First;
        Vector3 toBox = WorldMath.Offset(BoxCentreAt(first), context.Target.Position);
        double reach = context.Target.BoxSize.Length() * 0.5 +
                       (toBox - first.Line * Vector3.Dot(toBox, first.Line)).Length();
        int columns = Steps(reach, stepRight), rows = Steps(reach, stepUp);

        LineArray all = new(stepRight, stepUp, Enumerable.Empty<LinePlace>());
        List<LinePlace> reachable = new();
        for (int up = -rows; up <= rows; up++)
        for (int right = -columns; right <= columns; right++)
        {
            LinePlace place = new(right, up);
            if (place != LinePlace.First && TryPlan(Shift(all, place), out _)) reachable.Add(place);
        }
        LineArray array = new(stepRight, stepUp, reachable);
        FlightLog.Info($"{context.Tag} ARRAY built: drilling area {area.Width:0.00} m wide, {area.Height:0.00} m high; " +
                       $"grid step {stepRight:0.00} m to the sides, {stepUp:0.00} m up and down " +
                       $"({context.Settings.SpacingShare:0.00} of the area); ore box " +
                       $"({context.Target.BoxSize.X:0}, {context.Target.BoxSize.Y:0}, {context.Target.BoxSize.Z:0}); " +
                       $"looked {columns} steps to the sides and {rows} up and down; {array.All.Count} places, " +
                       $"minimum {context.Settings.MinCells} cells");
        return array;
    }

    private int Steps(double reach, double step)
    {
        int steps = (int)Math.Ceiling(reach / step);
        if (steps > MiningScenario.MaxGridSteps)
            FlightLog.Warn($"{context.Tag} ARRAY cut to {MiningScenario.MaxGridSteps} steps of {steps}: the ore box is big");
        return Math.Min(steps, MiningScenario.MaxGridSteps);
    }

    /// <summary>The way from the first line to the line at a place, in world axes.</summary>
    private Vector3 Shift(LineArray array, LinePlace place)
    {
        (double right, double up) = array.Offset(place);
        Vector3 local = ParallelLine.Axis(LineSide.Right, context.Plan.Nose).Times(right) +
                        ParallelLine.Axis(LineSide.Up, context.Plan.Nose).Times(up);
        return Vector3.Transform(local, Book.First.Start.Orientation);
    }

    /// <summary>The middle of the ship box when the ship is at a save point.</summary>
    private Vector3D BoxCentreAt(SavePoint point) => point.Start.Position + (Vector3D)Vector3.Transform(
        ShipAccess.BoxCentreInGrid(context.Grid) - Ship.PointOf(context.Grid), point.Start.Orientation);

    /// <summary>As for the first line, the box is crossed from the middle of the ship box.</summary>
    private bool TryPlan(Vector3 shift, out DrillPlan plan)
    {
        plan = default;
        SavePoint first = Book.First;
        return DrillPlan.TryCrossBox(BoxCentreAt(first) + (Vector3D)shift, (Vector3D)first.Line,
                   context.Target.Position, context.Target.BoxSize, out double near, out double far) &&
               DrillPlan.TryMake(near, far, first.Plan.CollectReach, out plan);
    }

    private void Queue(IEnumerable<LinePlace> places)
    {
        foreach (LinePlace place in places)
        {
            if (Candidate(place) is { } candidate) waiting.Enqueue(candidate);
        }
    }

    /// <summary>Null for a place whose line misses the ore box.</summary>
    private LineCandidate Candidate(LinePlace place)
    {
        SavePoint first = Book.First;
        if (place == LinePlace.First) return new LineCandidate(place, first);
        Vector3 shift = Shift(Book.Array, place);
        if (!TryPlan(shift, out DrillPlan plan)) return null;
        SavePoint point = new(plan, new Pose(first.Start.Position + (Vector3D)shift, first.Start.Orientation),
            first.Line, first.Marker) { Side = shift };
        return new LineCandidate(place, point);
    }

    /// <summary>Counts on for one slice of time. True when every line is counted.</summary>
    public bool Step()
    {
        Stopwatch slice = Stopwatch.StartNew();
        bool all = false;
        while (!all && slice.Elapsed.TotalMilliseconds < MiningScenario.SearchSliceMilliseconds) all = Piece();
        return all;
    }

    /// <summary>One piece of one line. True when every line is counted.</summary>
    private bool Piece()
    {
        if (current == null)
        {
            if (!waiting.TryDequeue(out current)) return true;
            sweep = LineSweep.Make(balls, current.Point.Start.Orientation, context.Plan.Nose, current.Point.Line,
                current.Point.Start.Position, current.Point.Plan.Length);
            next = sweep.From;
            cells = 0;
        }
        Stopwatch watch = Stopwatch.StartNew();
        cells += sweep.Piece(bodies, next, next + LineSweep.PieceMetres).Cells;
        cost.Add(watch.Elapsed);
        next += LineSweep.PieceMetres;
        if (next < sweep.To) return false;

        done.Add((current, cells));
        FlightLog.Info($"{context.Tag} ARRAY place {current.Place.Name}: ore cells in reach {cells}, " +
                       $"length {current.Point.Plan.Length:0.0} m");
        current = null;
        return waiting.Count == 0;
    }

    /// <summary>
    /// Takes the finished counts into the array and gives the waiting place with the most ore; null when none has
    /// enough.
    /// </summary>
    public LineCandidate Pick()
    {
        LineArray array = Book.Array;
        foreach ((LineCandidate line, int found) in done)
            array.Counted(line.Place, found, context.Settings.MinCells);
        LogMap($"before line {Book.Count + 1}");
        FlightLog.Info($"{context.Tag} COST array count: {cost.Describe()}");
        if (array.Best(Book.Current) is not { } best)
        {
            FlightLog.Info($"{context.Tag} ARRAY no waiting place has {context.Settings.MinCells} cells");
            return null;
        }
        LineCandidate chosen = done.First(d => d.Line.Place == best).Line;
        FlightLog.Info($"{context.Tag} ARRAY chosen: {best.Name}, {array[best].Cells} cells, " +
                       $"{array.Distance(Book.Current, best):0.00} m from {Book.Current.Name}, " +
                       $"length {chosen.Point.Plan.Length:0.0} m; {array.Waiting.Count()} places wait");
        return chosen;
    }

    private void LogMap(string moment)
    {
        FlightLog.Info($"{context.Tag} ARRAY map, {moment} (D drilled, * drilling, - skipped, X blocked, " +
                       ". misses the ore box; left to right and top to bottom as seen along the drills):");
        foreach (string row in Book.Array.Map()) FlightLog.Info($"{context.Tag} ARRAY {row}");
    }
}
