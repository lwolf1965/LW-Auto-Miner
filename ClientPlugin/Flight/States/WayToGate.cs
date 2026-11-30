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
        if (move.FellShort) return Blocked();
        Route.Arrived(stop);
        return Route.AtFirst ? Reached() : Next();
    }

    private StateOutcome Next()
    {
        while (true)
        {
            stop = Route.NextBack(IsClear);
            Vector3 way = WayTo(stop);
            if (way.Length() >= MiningScenario.NewLineShort / 2)
            {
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
        return StateOutcome.Fail(StopReason.BackOutBlocked);
    }
}
