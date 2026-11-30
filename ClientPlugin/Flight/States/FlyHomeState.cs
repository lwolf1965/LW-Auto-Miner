using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// To the point straight out from the dock, turning to the docked rotation on the way. Anything in the way, rock too,
/// stops the flight; the rays look from the faces that lead.
/// </summary>
internal sealed class FlyHomeState : IFlightState
{
    private readonly FlightContext context;
    private TurningLeg leg;

    public FlyHomeState(FlightContext context) => this.context = context;

    public string Status => FlightText.Returning(leg?.Along ?? 0, leg?.Length ?? 0);

    public StatusLight Light => StatusLights.Return;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter()
    {
        if (!ShipAccess.TryCentreOfMass(context.Grid, out Vector3 centre)) return StateOutcome.Fail(StopReason.Error);
        Quaternion docked = context.HomePlace().Orientation;
        // Where the centre of mass is when the docked rotation has the middle of the ship box at the home point.
        Vector3D goal = context.HomePoint() +
                        Vector3.Transform(centre - ShipAccess.BoxCentreInGrid(context.Grid), docked);
        Vector3 way = WorldMath.Offset(ShipAccess.GridTransform(context.Grid).ToWorld(centre), goal);
        float distance = way.Length();
        // Too short to fly: the turn on the spot that follows does the turning.
        if (distance < MiningScenario.HomeSkipDistance) return StateOutcome.Completed;
        leg = new TurningLeg(context.Tag, context.Input,
            new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }),
            centre, way / distance, docked, MiningScenario.Approach(distance));
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt) => StateOutcome.From(leg.Tick(dt, context.MotherSpeed));
}
