using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>One drilling: the plan, the pose to return to, and what the drilling states tell each other.</summary>
internal sealed class DrillRun
{
    private readonly FlightContext context;

    public DrillRun(FlightContext context, DrillPlan plan, WorldTransform start, DrillSwitch drills, VoxelBodies bodies)
    {
        this.context = context;
        Plan = plan;
        Start = start;
        Drills = drills;
        Bodies = bodies;
    }

    /// <summary>
    /// For a line beside the first one: the way from the first save point to <see cref="Start"/>, in world axes.
    /// Zero: this drilling starts at the save point.
    /// </summary>
    public Vector3 SideShift { get; init; }

    private Vector3 restoredSide;

    /// <summary>Where the way back along the drilling ends before the flight home: the first save point.</summary>
    public Vector3D Gate => Start.Position - (Vector3D)(SideShift + restoredSide);

    public bool IsBesideTheSavePoint => (SideShift + restoredSide).Length() > MiningScenario.LineUpTolerance;

    public DrillPlan Plan { get; }
    public WorldTransform Start { get; }
    public DrillSwitch Drills { get; }
    public VoxelBodies Bodies { get; }
    public EscapePolicy Escapes { get; } = new(MiningScenario.SameSpot, MiningScenario.CircleTries, MiningScenario.BackOffTries);

    public EscapeMethod Escape { get; set; }

    /// <summary>The latest stall.</summary>
    public double BlockedDepth { get; set; }
    public bool BlockedInOre { get; set; }

    /// <summary>Up to this depth the drills remove without looking for ore (after an escape).</summary>
    public double RemoveUntil { get; set; }

    /// <summary>Nothing more to drill on this line: another trip along it would be empty.</summary>
    public bool LineUsedUp { get; set; }

    /// <summary>Set when going forward was given up; the final status after the way back.</summary>
    public string StuckText { get; set; }

    /// <summary>The sideways move of the drill line, to keep off a tight side.</summary>
    public Vector3 LineShift { get; private set; }

    public Vector3D Origin => Start.Position + LineShift;

    /// <summary>The place on the drill line at a depth, worked out in double.</summary>
    public Vector3D PointAt(double depth) => Origin + (Vector3D)context.Line * depth;

    public double Depth => Vector3.Dot(FromOrigin, context.Line);

    public double OffLine => Across(FromOrigin).Length();

    private Vector3 FromOrigin => WorldMath.Offset(Origin, ShipAccess.ShipTransform(context.Grid).Position);

    private Vector3 Across(Vector3 offset) => offset - context.Line * Vector3.Dot(offset, context.Line);

    /// <summary>Where collecting first began, and the drill line then. Null: this drilling has only removed rock.</summary>
    public (double Depth, Vector3 Shift)? CollectEntry { get; private set; }

    /// <summary>
    /// Goes on from where an earlier trip stopped: collecting began on that trip, so the way back is slow up to there.
    /// The drill line gets the shift it had at the stop.
    /// </summary>
    public void ContinueFrom(ResumePoint point)
    {
        CollectEntry = (point.CollectDepth, point.CollectShift);
        LineShift = point.Shift;
    }

    /// <summary>Called whenever the drills start to collect. Only the first call counts.</summary>
    public void NoteCollect() => CollectEntry ??= (Depth, LineShift);

    /// <summary>
    /// Moves the drill line sideways by the way the ship moved to get off a tight side, as far as the line may move in
    /// all. The ship's own drift off the line is not part of it.
    /// </summary>
    public void ShiftLine(Vector3 moved) =>
        LineShift = ReturnRules.Shifted(LineShift, Across(moved), MiningScenario.LineShiftMax);

    public SavedDrill Capture() =>
        new(Plan.BoxNear, Plan.BoxFar, Plan.CollectReach, Plan.Length,
            SavedPose.From(new Pose(Start.Position, Start.Orientation)), SavedVector.From(context.Line), context.RockAhead,
            SavedVector.From(LineShift),
            CollectEntry is { } entry ? new SavedCollectEntry(entry.Depth, SavedVector.From(entry.Shift)) : null,
            StuckText, SavedVector.From(SideShift + restoredSide));

    /// <summary>What a new run does not know: how far the line had moved, where collecting began, why it gave up.</summary>
    public void Restore(SavedDrill saved)
    {
        LineShift = saved.LineShift.ToVector3();
        CollectEntry = saved.CollectEntry is { Shift: not null } entry ? (entry.Depth, entry.Shift.ToVector3()) : null;
        StuckText = saved.StuckText;
        restoredSide = saved.SideShift?.ToVector3() ?? Vector3.Zero;
    }

    public void RestoreEntryLine() => LineShift = CollectEntry?.Shift ?? Vector3.Zero;

    public string DescribeDrift()
    {
        WorldTransform pose = ShipAccess.GridTransform(context.Grid);
        double side = OffLine;
        return $"off the drill line {side:0.000} m, turned {ShipAccess.AngleDegrees(pose.Orientation, Start.Orientation):0.00} deg";
    }

    public (Vector3 Direction, double Distance) WayTo(double depth)
    {
        Vector3 way = WorldMath.Offset(ShipAccess.ShipTransform(context.Grid).Position, Origin + context.Line.Times(depth));
        float length = way.Length();
        return (length > 0 ? way / length : context.Line, length);
    }
}
