using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ClientPlugin.Flight;

/// <summary>
/// A place for a drill line: whole grid steps to the right of the first line and up from it, seen along the drills with
/// the ship's up on top. Left and down are below zero.
/// </summary>
internal readonly record struct LinePlace(int Right, int Up)
{
    public static readonly LinePlace First = new(0, 0);

    public string Name => this == First
        ? "centre"
        : string.Join(" ", new[]
        {
            Right == 0 ? null : $"{(Right > 0 ? "right" : "left")} {Math.Abs(Right)}",
            Up == 0 ? null : $"{(Up > 0 ? "up" : "down")} {Math.Abs(Up)}"
        }.Where(part => part != null));
}

/// <summary>
/// Waiting: not drilled, may be picked. Skipped: it had too few ore cells at a count (counts only go down, as the ore
/// is only removed). Blocked: the miner could not get to it.
/// </summary>
internal enum PlaceStatus { Waiting, Drilling, Drilled, Skipped, Blocked }

internal sealed class PlaceState
{
    public PlaceState(LinePlace place) => Place = place;

    public LinePlace Place { get; }
    public PlaceStatus Status { get; set; }

    /// <summary>Ore cells in reach at the first count of the deposit, for the log.</summary>
    public int? FirstCount { get; set; }

    /// <summary>Ore cells in reach at the newest count that decides.</summary>
    public int? Cells { get; set; }
}

/// <summary>All places of one deposit, a grid around the first line, each with its ore count. Pure.</summary>
internal sealed class LineArray
{
    private readonly Dictionary<LinePlace, PlaceState> places;

    /// <param name="stepRight">Metres between places side by side.</param>
    /// <param name="stepUp">Metres between places one above the other.</param>
    /// <param name="reachable">The places whose line crosses the ore box. The first line's place is always one.</param>
    public LineArray(double stepRight, double stepUp, IEnumerable<LinePlace> reachable)
    {
        StepRight = stepRight;
        StepUp = stepUp;
        places = reachable.Append(LinePlace.First).Distinct().ToDictionary(p => p, p => new PlaceState(p));
    }

    public double StepRight { get; }
    public double StepUp { get; }

    public IReadOnlyCollection<PlaceState> All => places.Values;

    public PlaceState this[LinePlace place] => places[place];

    /// <summary>The places that may still be picked, from the top row down, each row from left to right.</summary>
    public IEnumerable<LinePlace> Waiting => places.Values.Where(s => s.Status == PlaceStatus.Waiting)
        .Select(s => s.Place).OrderByDescending(p => p.Up).ThenBy(p => p.Right);

    /// <summary>How far a place lies from the first line, to the right and up, in metres.</summary>
    public (double Right, double Up) Offset(LinePlace place) => (place.Right * StepRight, place.Up * StepUp);

    public double Distance(LinePlace from, LinePlace to)
    {
        (double right, double up) = Offset(new LinePlace(to.Right - from.Right, to.Up - from.Up));
        return Math.Sqrt(right * right + up * up);
    }

    /// <summary>
    /// At the first count: another place holds clearly more ore than the first line (an earlier trip has mined it), and
    /// at least the minimum. Places that were not counted in time do not count.
    /// </summary>
    public bool FirstIsPoor(int minimum, double factor)
    {
        int own = places[LinePlace.First].FirstCount ?? 0;
        int best = places.Values.Where(s => s.Status == PlaceStatus.Waiting).Select(s => s.FirstCount ?? 0).DefaultIfEmpty(0).Max();
        return best >= minimum && best > own * factor;
    }

    /// <summary>A count that is only remembered; it decides nothing.</summary>
    public void Remember(LinePlace place, int cells) => places[place].FirstCount ??= cells;

    /// <summary>The newest count of a waiting place; one with fewer cells than the minimum is skipped for good.</summary>
    public void Counted(LinePlace place, int cells, int minimum)
    {
        PlaceState state = places[place];
        state.FirstCount ??= cells;
        state.Cells = cells;
        if (state.Status == PlaceStatus.Waiting && cells < minimum) state.Status = PlaceStatus.Skipped;
    }

    /// <summary>
    /// The waiting place with the most ore cells; among equal ones the nearest to <paramref name="from"/>. Null if none
    /// is waiting with a count.
    /// </summary>
    public LinePlace? Best(LinePlace from) => places.Values
        .Where(s => s.Status == PlaceStatus.Waiting && s.Cells != null)
        .OrderByDescending(s => s.Cells.Value)
        .ThenBy(s => Distance(from, s.Place))
        .Select(s => (LinePlace?)s.Place)
        .FirstOrDefault();

    /// <summary>
    /// The array as lines of text for the log, the top row first, left to right as seen along the drills. A number is
    /// the newest count (the first one where there is no newer). After it: D drilled, * being drilled, - skipped,
    /// X blocked. A dot is a place whose line misses the ore box.
    /// </summary>
    public IEnumerable<string> Map()
    {
        int left = places.Keys.Min(p => p.Right), right = places.Keys.Max(p => p.Right);
        int bottom = places.Keys.Min(p => p.Up), top = places.Keys.Max(p => p.Up);
        yield return "columns " + string.Concat(Enumerable.Range(left, right - left + 1).Select(c => $"{c,7}"));
        for (int up = top; up >= bottom; up--)
        {
            StringBuilder row = new($"row {up,3} ");
            for (int column = left; column <= right; column++)
                row.Append(places.TryGetValue(new LinePlace(column, up), out PlaceState s) ? $"{Cell(s),7}" : "      .");
            yield return row.ToString();
        }
    }

    private static string Cell(PlaceState state) =>
        $"{(state.Cells ?? state.FirstCount)?.ToString() ?? "?"}{Mark(state.Status)}";

    private static char Mark(PlaceStatus status) => status switch
    {
        PlaceStatus.Drilling => '*',
        PlaceStatus.Drilled => 'D',
        PlaceStatus.Skipped => '-',
        PlaceStatus.Blocked => 'X',
        _ => ' '
    };
}
