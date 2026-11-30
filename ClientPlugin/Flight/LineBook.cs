using Keen.VRage.Library.Mathematics;
using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>
/// The drill lines of one deposit. The first is the line of the approach and starts at the save point; the others run
/// beside it, at places of a grid (<see cref="LineArray"/>), and the miner moves sideways to their starts. Pure.
/// </summary>
internal sealed class LineBook
{
    private readonly List<LinePlace> begun = new() { LinePlace.First };

    public LineBook(SavePoint first) => First = first;

    public SavePoint First { get; }

    /// <summary>All places of the deposit. Null until it has been built.</summary>
    public LineArray Array { get; private set; }

    /// <summary>Where the ship has been since it left the first save point, for the way back.</summary>
    public LineRoute Route { get; } = new();

    /// <summary>The places of the lines, in the order they were begun, the first line included.</summary>
    public IReadOnlyList<LinePlace> Begun => begun;

    /// <summary>The place of the newest line.</summary>
    public LinePlace Current => begun[^1];

    /// <summary>Lines begun, the first included.</summary>
    public int Count => begun.Count;

    /// <summary>The newest line has no more ore in reach: the next drilling needs another one.</summary>
    public bool CurrentDone { get; private set; }

    /// <summary>No further line will be tried: none holds enough ore, or the way to the best one is blocked.</summary>
    public bool Closed { get; private set; }

    public bool CanAdd => !Closed;

    /// <summary>Where the newest line stopped; null: it has no such point, or it is finished.</summary>
    public ResumePoint Resume { get; private set; }

    /// <summary>A drilling of the newest line is over, at this depth.</summary>
    public void Stopped(double depth, Vector3 shift, (double Depth, Vector3 Shift)? collect) =>
        Resume = CurrentDone ? null : ResumePoint.After(Resume, depth, shift, collect);

    public void Use(LineArray array)
    {
        Array = array;
        foreach (LinePlace place in begun) array[place].Status = PlaceStatus.Drilled;
        if (!CurrentDone) array[Current].Status = PlaceStatus.Drilling;
    }

    public void FinishCurrent()
    {
        CurrentDone = true;
        Resume = null;
        if (Array != null) Array[Current].Status = PlaceStatus.Drilled;
    }

    public void Close() => Closed = true;

    public void Block(LinePlace place) => Array[place].Status = PlaceStatus.Blocked;

    public void Begin(LinePlace place)
    {
        if (Array != null)
        {
            Array[Current].Status = PlaceStatus.Drilled;
            Array[place].Status = PlaceStatus.Drilling;
        }
        begun.Add(place);
        CurrentDone = false;
        Resume = null;
    }
}
