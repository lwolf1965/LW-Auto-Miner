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

    /// <summary>Set when going forward was given up; the final status after the way back.</summary>
    public string StuckText { get; set; }

    /// <summary>The sideways move of the drill line, to keep off a tight side.</summary>
    public Vector3D LineShift { get; private set; }

    public Vector3D Origin => Start.Position + LineShift;

    public double Depth => Vector3.Dot(FromOrigin, context.Line);

    public double OffLine => Across(FromOrigin).Length();

    private Vector3 FromOrigin => (Vector3)(ShipAccess.Transform(context.Grid).Position - Origin);

    private Vector3 Across(Vector3 offset) => offset - context.Line * Vector3.Dot(offset, context.Line);

    /// <summary>Where collecting first began, and the drill line then. Null: this drilling has only removed rock.</summary>
    public (double Depth, Vector3D Shift)? CollectEntry { get; private set; }

    /// <summary>Called whenever the drills start to collect. Only the first call counts.</summary>
    public void NoteCollect() => CollectEntry ??= (Depth, LineShift);

    /// <summary>
    /// Moves the drill line sideways by the way the ship moved to get off a tight side, as far as the line may move in
    /// all. The ship's own drift off the line is not part of it.
    /// </summary>
    public void ShiftLine(Vector3 moved) =>
        LineShift = (Vector3D)ReturnRules.Shifted((Vector3)LineShift, Across(moved), MiningScenario.LineShiftMax);

    public void RestoreEntryLine() => LineShift = CollectEntry?.Shift ?? Vector3D.Zero;

    public string DescribeDrift()
    {
        var pose = ShipAccess.Transform(context.Grid);
        var side = OffLine;
        return $"off the drill line {side:0.000} m, turned {ShipAccess.AngleDegrees(pose.Orientation, Start.Orientation):0.00} deg";
    }

    public (Vector3 Direction, double Distance) WayTo(double depth)
    {
        var way = (Vector3)(Origin + (Vector3D)(context.Line * (float)depth) - ShipAccess.Transform(context.Grid).Position);
        var length = way.Length();
        return (length > 0 ? way / length : context.Line, length);
    }
}
