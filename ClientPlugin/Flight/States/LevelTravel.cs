using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The way of a miner with its drills down (see <see cref="LevelRoute"/>): a turn on the spot to level, cockpit towards
/// the goal; straight up to the cruise height; level to above the goal. Out the turn comes first, on the way home the
/// climb, which starts close to rock. Anything in the way, rock too, stops the flight.
/// </summary>
internal sealed class LevelTravel
{
    private enum Part { Turn, Climb, Cruise, Done }

    private readonly FlightContext context;
    private readonly Func<Vector3> goal;
    private readonly bool turnFirst;
    private readonly string label;
    private Part part;
    private AlignStep turn;
    private StraightLeg leg;
    private bool turned, climbed, ended;

    /// <param name="goal">The way from the ship to the place to end above, in world axes, as it is now.</param>
    public LevelTravel(FlightContext context, Func<Vector3> goal, bool turnFirst, string label)
    {
        this.context = context;
        this.goal = goal;
        this.turnFirst = turnFirst;
        this.label = label;
    }

    public bool Turning => part == Part.Turn;
    public double Along => leg?.Along ?? 0;
    public double Length => leg?.Length ?? 0;

    public void Resumed() => leg?.Resumed();

    /// <summary>The Dock button: the ship stops where it is; <see cref="Tick"/> says when it stands.</summary>
    public void EndHere(string why)
    {
        ended = true;
        leg?.EndHere(why);
    }

    /// <summary>The unit vector up, where the ship is.</summary>
    public static Vector3 Up(FlightContext context) => -Vector3.Normalize(ShipAccess.Gravity(context.Grid));

    /// <summary>How far up the cruise height is from where the ship is.</summary>
    public static double ClimbLeft(FlightContext context)
    {
        Vector3D centre = ShipAccess.BoxCentre(context.Grid);
        return LevelRoute.Climb(WorldMath.Offset(centre, context.HomePoint()),
            WorldMath.Offset(centre, context.Target.Position), Up(context), MiningScenario.LevelHeight);
    }

    public StateOutcome Begin() => Next();

    public StateOutcome Tick(double dt)
    {
        if (part == Part.Done) return StateOutcome.Completed;
        if (part == Part.Turn)
        {
            if (ended)
            {
                context.Input.Write(Vector3.Zero); // ends the turn rate too
                return StateOutcome.Completed;
            }
            StepState step = turn.Tick(dt, context.MotherSpeed);
            return step.Arrived ? Next() : StateOutcome.From(step);
        }
        StepState travel = leg.Tick(dt, context.MotherSpeed);
        if (!travel.Arrived) return StateOutcome.From(travel);
        return ended ? StateOutcome.Completed : Next();
    }

    private StateOutcome Next()
    {
        leg = null;
        turn = null;
        if (!turned && (turnFirst || climbed)) return BeginTurn();
        if (!climbed) return BeginClimb();
        if (part != Part.Cruise) return BeginCruise();
        part = Part.Done;
        Vector3 left = LevelRoute.Across(goal(), Up(context));
        FlightLog.Info($"{context.Tag} LEVEL {label}: above the goal, {left.Length():0.00} m off it level");
        return StateOutcome.Completed;
    }

    private StateOutcome BeginTurn()
    {
        turned = true;
        part = Part.Turn;
        Quaternion now = ShipAccess.ShipTransform(context.Grid).Orientation;
        Vector3 up = Up(context);
        Vector3 heading = LevelRoute.Across(goal(), up);
        if (heading.Length() < MiningScenario.LevelShortest) heading = Vector3.Zero; // nearly above it: no yaw
        Quaternion wanted = LevelRoute.Level(now, context.Plan.Nose, context.Plan.Front, -up, heading);
        FlightLog.Info($"{context.Tag} LEVEL {label}: turn {ShipAccess.AngleDegrees(now, wanted):0.0} deg to level, " +
                       $"cockpit to the goal ({heading.Length():0.0} m away level)");
        turn = new AlignStep(context.Tag, context.Input, wanted);
        return StateOutcome.Running;
    }

    private StateOutcome BeginClimb()
    {
        climbed = true;
        double climb = ClimbLeft(context);
        FlightLog.Info($"{context.Tag} LEVEL {label}: climb {climb:0.0} m (cruise {MiningScenario.LevelHeight:0} m over " +
                       $"the higher of dock and ore point), gravity={ShipAccess.Gravity(context.Grid).Length():0.000}");
        if (climb < MiningScenario.LevelShortest) return Next();
        part = Part.Climb;
        return Fly(Up(context), climb);
    }

    private StateOutcome BeginCruise()
    {
        part = Part.Cruise;
        Vector3 across = LevelRoute.Across(goal(), Up(context));
        double length = across.Length();
        FlightLog.Info($"{context.Tag} LEVEL {label}: level flight {length:0.0} m");
        if (length < MiningScenario.LevelShortest) return Next();
        return Fly(across / (float)length, length);
    }

    /// <summary>A leg from the rotation the ship has now, which it keeps.</summary>
    private StateOutcome Fly(Vector3 direction, double distance)
    {
        Quaternion toShip = Quaternion.Inverse(ShipAccess.ShipTransform(context.Grid).Orientation);
        leg = new StraightLeg(context.Tag, context.Input,
            new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }),
            ShipAxes.MoveAxis(Vector3.Transform(direction, toShip)), direction, MiningScenario.Approach(distance),
            rockStandOff: null);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }
}
