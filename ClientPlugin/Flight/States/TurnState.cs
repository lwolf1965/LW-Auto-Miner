using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The nose towards the marker or the save point. A miner with its drills down does the first part of its way here
/// instead (<see cref="LevelTravel"/>): it ends above the marker or the save point, level.
/// </summary>
internal sealed class TurnState : IFlightState
{
    private readonly FlightContext context;
    private TurnStep turn;
    private LevelTravel level;

    public TurnState(FlightContext context) => this.context = context;

    public string Status => level is { Turning: false }
        ? FlightText.Travelling(level.Along, level.Length)
        : FlightText.Turning;

    public StatusLight Light => StatusLights.Travel;

    public void Resumed() => level?.Resumed();

    public StateOutcome Enter()
    {
        if (context.Plan.Level)
        {
            level = new LevelTravel(context, Goal, turnFirst: true, "out");
            return level.Begin() is { Failure: not StopReason.None } failed ? failed : StateOutcome.Running;
        }
        Vector3D aim = context.SavePoint == null
            ? context.Target.Position
            : ShipAccess.BoxCentre(context.Grid) + context.WayToSavePoint();
        turn = new TurnStep(context.Tag, context.Input, context.Plan.Nose, aim);
        return StateOutcome.Running;
    }

    private Vector3 Goal() => context.SavePoint == null
        ? WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), context.Target.Position)
        : context.WayToSavePoint();

    public StateOutcome Tick(double dt)
    {
        if (level != null) return TickLevel(dt);
        if (!context.Recalled) return StateOutcome.From(turn.Tick(dt, context.MotherSpeed));
        context.Input.Write(Vector3.Zero); // ends the turn rate too
        return StateOutcome.Raise(FlightSignal.Recall);
    }

    private StateOutcome TickLevel(double dt)
    {
        if (context.Recalled) level.EndHere("dock button");
        StateOutcome outcome = level.Tick(dt);
        return context.Recalled && outcome.Signal == FlightSignal.Completed
            ? StateOutcome.Raise(FlightSignal.Recall)
            : outcome;
    }
}
