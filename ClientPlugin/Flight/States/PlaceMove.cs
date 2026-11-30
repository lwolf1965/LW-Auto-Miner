using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// One straight move with the drills off, to or from the start of a line, from where the ship is. It may go across two
/// ship axes at once. It tries the room: contact, or a ship that gets no further, ends it.
/// </summary>
internal sealed class PlaceMove
{
    private readonly FlightContext context;
    private readonly Vector3 way;
    private readonly Quaternion heading;
    private readonly string label;
    private StraightLeg leg;
    private ProgressWatch progress;
    private bool stalled;

    /// <param name="way">The move, in world axes.</param>
    /// <param name="heading">The rotation the ship holds.</param>
    /// <param name="label">For the log.</param>
    public PlaceMove(FlightContext context, Vector3 way, Quaternion heading, string label)
    {
        this.context = context;
        this.way = way;
        this.heading = heading;
        this.label = label;
    }

    /// <summary>The axis to thrust along for a move, in ship axes, for the ship as it is turned now.</summary>
    public static Vector3 AxisFor(FlightContext context, Vector3 way) => ShipAxes.MoveAxis(
        Vector3.Transform(way, Quaternion.Inverse(ShipAccess.GridTransform(context.Grid).Orientation)));

    public double Length => way.Length();

    public double Along => leg?.Along ?? 0;

    /// <summary>Contact or no progress ended the move, or it stopped well before its end.</summary>
    public bool FellShort =>
        stalled || leg.LimitHit != StopReason.None || Length - leg.Along > MiningScenario.NewLineShort;

    /// <summary>A failure that only says that there is no room.</summary>
    public static bool IsNoRoom(StopReason failure) =>
        failure is StopReason.TurnFailed or StopReason.OffLine or StopReason.TimeLimit;

    public bool TryBegin()
    {
        Vector3 axis = AxisFor(context, way);
        FlightLog.Info($"{context.Tag} MOVE {label}: {Length:0.00} m, grid {ShipAxes.NameOf(axis)}");
        leg = context.InRockLeg(axis, Vector3.Normalize(way), MiningScenario.LineUp(Length), contactEndsLeg: true,
            heading: heading);
        if (!leg.TryBegin()) return false;
        progress = new ProgressWatch(FlightLimits.ProgressDistance, FlightLimits.NoProgressSeconds);
        return true;
    }

    public StepState Tick(double dt)
    {
        if (!leg.Braking && progress.Stalled(leg.Along, dt))
        {
            stalled = true;
            leg.EndHere("no progress");
        }
        StepState step = leg.Tick(dt, context.MotherSpeed);
        if (step.Arrived || step.Failure != StopReason.None) LogEnd(step);
        return step;
    }

    public void Resumed() => leg?.Resumed();

    private void LogEnd(in StepState step)
    {
        double degrees = ShipAccess.AngleDegrees(ShipAccess.GridTransform(context.Grid).Orientation, heading);
        FlightLog.Info($"{context.Tag} MOVE {label} ended: moved {leg.Along:0.00} of {Length:0.00} m, " +
                       $"{degrees:0.00} deg off the line's rotation, limit={leg.LimitHit}, stalled={stalled}, " +
                       $"failure={step.Failure}");
    }
}
