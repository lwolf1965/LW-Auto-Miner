using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// A flight around the mother ship: turn the nose to a waypoint, fly there, turn the nose back to where the flight was
/// going. A state runs it before its own leg, so the state's own leg starts as if nothing had been in the way. Lone 3 Dec.
/// </summary>
internal sealed class DetourFlight
{
    private enum Part { TurnOut, Fly, TurnBack, Done }

    private readonly FlightContext context;
    private readonly Vector3D[] waypoints;
    private readonly Vector3D finalAim;
    private int next;
    private Part part = Part.TurnOut;
    private TurnStep turn;
    private StraightLeg leg;
    private bool ended;

    public DetourFlight(FlightContext context, Vector3D[] waypoints, Vector3D finalAim)
    {
        this.context = context;
        this.waypoints = waypoints;
        this.finalAim = finalAim;
        turn = new TurnStep(context.Tag, context.Input, context.Plan.Nose, waypoints[0]);
    }

    public double Along => leg?.Along ?? 0;
    public double Length => leg?.Length ?? 0;
    public bool Flying => part == Part.Fly;

    /// <summary>The waypoint the flight is at or on its way to.</summary>
    public Vector3D Current => waypoints[System.Math.Min(next, waypoints.Length - 1)];

    public void Resumed() => leg?.Resumed();

    /// <summary>The Dock button: no more turning; a leg in flight brakes where it is.</summary>
    public void EndHere(string why)
    {
        ended = true;
        leg?.EndHere(why);
    }

    /// <summary>Arrived: the nose is towards the final aim, or the flight was ended here.</summary>
    public StepState Tick(double dt)
    {
        switch (part)
        {
            case Part.TurnOut:
                if (ended) return Finish();
                StepState turned = turn.Tick(dt, context.MotherSpeed);
                if (!turned.Arrived || turned.Failure != StopReason.None) return turned;
                return BeginLeg();
            case Part.Fly:
                StepState flown = leg.Tick(dt, context.MotherSpeed);
                if (!flown.Arrived || flown.Failure != StopReason.None) return flown;
                if (ended) return Finish();
                return NextWaypoint();
            case Part.TurnBack:
                if (ended) return Finish();
                StepState back = turn.Tick(dt, context.MotherSpeed);
                if (!back.Arrived || back.Failure != StopReason.None) return back;
                return Finish();
            default:
                return StepState.Done;
        }
    }

    /// <summary>The turn to the next waypoint, or after the last one the turn back to where the flight was going.</summary>
    private StepState NextWaypoint()
    {
        next++;
        bool more = next < waypoints.Length;
        turn = new TurnStep(context.Tag, context.Input, context.Plan.Nose, more ? waypoints[next] : finalAim);
        part = more ? Part.TurnOut : Part.TurnBack;
        return StepState.Running;
    }

    private StepState Finish()
    {
        part = Part.Done;
        return StepState.Done;
    }

    private StepState BeginLeg()
    {
        Vector3 way = WorldMath.Offset(ShipAccess.BoxCentre(context.Grid), waypoints[next]);
        float distance = way.Length();
        if (distance < MiningScenario.HomeSkipDistance)
        {
            // Already at the waypoint: the next turn.
            return NextWaypoint();
        }
        leg = new StraightLeg(context.Tag, context.Input,
            context.OwnGridCheck(), context.Plan.Nose,
            way / distance, MiningScenario.Approach(distance), rockStandOff: null);
        if (!leg.TryBegin()) return StepState.Fail(StopReason.NoThrust);
        part = Part.Fly;
        return StepState.Running;
    }
}
