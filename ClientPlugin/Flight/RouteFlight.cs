using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// A flight through free space along a list of corners, one straight move after the other, the rotation held: the ship
/// does not turn to its way. A miner at the rock, with its drills in it, cannot turn on the spot; it backs out first,
/// and the turn to the way home comes after the last corner, in free space. The corners are in the world, the
/// middle of the ship box. The first move may start with the drills in rock.
/// </summary>
internal sealed class RouteFlight
{
    private readonly FlightContext context;
    private readonly Vector3D[] corners;
    private readonly Quaternion heading;
    private StraightLeg leg;
    private int next;

    public RouteFlight(FlightContext context, Vector3D[] corners)
    {
        this.context = context;
        this.corners = corners;
        heading = ShipAccess.GridTransform(context.Grid).Orientation;
    }

    public double Along => leg?.Along ?? 0;
    public double Length => leg?.Length ?? 0;

    public void Resumed() => leg?.Resumed();

    /// <summary>Running, Done when there is no corner left to fly to, or a failure.</summary>
    public StepState Begin() => BeginLeg();

    public StepState Tick(double dt)
    {
        StepState step = leg.Tick(dt, context.MotherSpeed);
        if (!step.Arrived || step.Failure != StopReason.None) return step;
        next++;
        return BeginLeg();
    }

    private StepState BeginLeg()
    {
        while (next < corners.Length)
        {
            Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), corners[next]);
            float distance = way.Length();
            if (distance < MiningScenario.HomeSkipDistance)
            {
                next++;
                continue;
            }
            Vector3 direction = way / distance;
            Vector3 axis = PlaceMove.AxisFor(context, way);
            FlightLog.Info($"{context.Tag} ROUTE corner {next + 1} of {corners.Length}: {distance:0.0} m, rotation held, " +
                           $"grid {ShipAxes.NameOf(axis)}");
            LegProfile profile = MiningScenario.Approach(distance);
            // The first move may start with the drills in the rock: rock does not count for it.
            leg = next == 0 && context.Drill != null
                ? context.InRockLeg(axis, direction, profile, contactEndsLeg: false, heading: heading)
                : new StraightLeg(context.Tag, context.Input,
                    new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }), axis, direction, profile,
                    rockStandOff: null, heading: heading);
            return leg.TryBegin() ? StepState.Running : StepState.Fail(StopReason.NoThrust);
        }
        return StepState.Done;
    }
}
