using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// From a line start back to the first save point, where the way home begins: straight where the asteroid data has
/// room, else along the moves flown before (<see cref="LineRoute"/>).
/// </summary>
internal sealed class WayToGate
{
    private readonly FlightContext context;
    private readonly Quaternion heading;
    private PlaceMove move;
    private Vector3 stop; // where the move goes, as in the route
    private readonly Queue<Vector3D> legs = new(); // moves out to free space, across and in, before the stop
    private int retries; // the same move again after it ended short, since the last stop reached

    /// <summary>
    /// A move that ended short after real progress is flown again from where it stopped (M1, 11 Dec 15:43: a heavy ship
    /// drifted 0.302 m from the line, limit 0.3, after 1.4 of 4.7 m, and the flight stopped as blocked with nothing in the
    /// way). Two tries; a move that makes no progress is blocked at once.
    /// </summary>
    private const int MaxRetries = 2;

    public WayToGate(FlightContext context, Quaternion heading)
    {
        this.context = context;
        this.heading = heading;
    }

    private LineRoute Route => context.Lines.Route;

    public void Resumed() => move?.Resumed();

    public StateOutcome Begin() => Next();

    public StateOutcome Tick(double dt)
    {
        StepState step = move.Tick(dt);
        if (PlaceMove.IsNoRoom(step.Failure)) return Blocked();
        if (step.Failure != StopReason.None) return StateOutcome.From(step);
        if (!step.Arrived) return StateOutcome.Running;
        if (move.FellShort) return FellShort();
        if (legs.Count > 0) return NextLeg();
        retries = 0;
        Route.Arrived(stop);
        return Route.AtFirst ? Reached() : Next();
    }

    /// <summary>The next of the moves via free space: out along the line, across, and in to the stop.</summary>
    private StateOutcome NextLeg()
    {
        while (legs.Count > 0)
        {
            Vector3D target = legs.Dequeue();
            Vector3 way = WorldMath.Offset(ShipAccess.ShipTransform(context.Grid).Position, target);
            if (way.Length() < MiningScenario.NewLineShort / 2) continue;
            move = new PlaceMove(context, way, heading, $"back via free space, {legs.Count + 1} moves left");
            return move.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
        }
        retries = 0;
        Route.Arrived(stop);
        return Route.AtFirst ? Reached() : Next();
    }

    /// <summary>The move ended short: again from here when it got somewhere (a plain move, not one via free space).</summary>
    private StateOutcome FellShort()
    {
        if (legs.Count > 0 || retries >= MaxRetries || move.Along < MiningScenario.NewLineShort / 2) return Blocked();
        retries++;
        FlightLog.Info($"{context.Tag} NEWLINE the way back ended short after {move.Along:0.00} of {move.Length:0.00} m: " +
                       $"again from here ({retries} of {MaxRetries})");
        return Next();
    }

    private StateOutcome Next()
    {
        while (true)
        {
            stop = Route.NextBack(IsClear);
            Vector3 way = WayTo(stop);
            if (way.Length() >= MiningScenario.NewLineShort / 2)
            {
                // Rock between the line starts: back out of it along the line, across in free space, and in again.
                Vector3D target = context.Lines.First.Start.Position + (Vector3D)stop;
                if (!RockPath.Check(context, context.Drill.Bodies.Found, way).Clear &&
                    ViaRoute.Find(context, target, context.Lines.First.Line, "back") is { } via)
                {
                    legs.Clear();
                    legs.Enqueue(via.Retreat);
                    legs.Enqueue(via.Across);
                    legs.Enqueue(target);
                    return NextLeg();
                }
                move = new PlaceMove(context, way, heading, $"back, {Route.Stops.Count} stops left");
                return move.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
            }
            Route.Arrived(stop);
            if (Route.AtFirst) return Reached();
        }
    }

    private Vector3 WayTo(Vector3 to) => WorldMath.Offset(ShipAccess.ShipTransform(context.Grid).Position,
        context.Lines.First.Start.Position + (Vector3D)to);

    private bool IsClear(Vector3 to)
    {
        Vector3 way = WayTo(to);
        RockPathReport report = RockPath.Check(context, context.Drill.Bodies.Found, way);
        FlightLog.Info($"{context.Tag} PATH back, straight {way.Length():0.00} m past earlier stops: {report.Describe()}");
        return report.Clear;
    }

    private StateOutcome Reached()
    {
        FlightLog.Info($"{context.Tag} NEWLINE back at the first save point: {WayTo(Vector3.Zero).Length():0.000} m from it");
        return StateOutcome.Completed;
    }

    private StateOutcome Blocked()
    {
        FlightLog.Warn($"{context.Tag} NEWLINE the way back to the first save point is blocked, " +
                       $"{WayTo(Vector3.Zero).Length():0.00} m from it");
        return StateOutcome.Fail(StopReason.Blocked);
    }
}
