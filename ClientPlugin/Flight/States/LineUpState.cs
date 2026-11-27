using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// A turn on the spot can move the ship a metre or two. This moves the connector back onto the dock line: one short
/// stretch per ship axis across it, in two rounds.
/// </summary>
internal sealed class LineUpState : IFlightState
{
    private const int Rounds = 2;

    private readonly FlightContext context;
    private readonly Queue<Vector3> sides = new();
    private StraightLeg leg;
    private int round;

    public LineUpState(FlightContext context) => this.context = context;

    public string Status => FlightText.Docking;

    public StatusLight Light => StatusLights.Return;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter() => Next();

    public StateOutcome Tick(double dt)
    {
        var step = leg.Tick(dt, context.MotherSpeed);
        return step.Arrived ? Next() : StateOutcome.From(step);
    }

    private StateOutcome Next()
    {
        while (true)
        {
            while (sides.Count > 0)
            {
                var side = sides.Dequeue();
                var world = Vector3.Transform(side, ShipAccess.Transform(context.Grid).Orientation);
                var distance = Vector3.Dot(DockPose.Across(context.PivotNow(), context.HomePlace()), world);
                if (Math.Abs(distance) <= MiningScenario.LineUpTolerance) continue;
                var sign = distance > 0 ? 1f : -1f;
                // Leaving and reaching the dock, the mother ship is not an obstacle.
                leg = new StraightLeg(context.Tag, context.Input, context.DockCheck(), side * sign, world * sign,
                    MiningScenario.LineUp(Math.Abs(distance)), rockStandOff: null);
                return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
            }

            var off = DockPose.Across(context.PivotNow(), context.HomePlace()).Length();
            FlightLog.Info($"{context.Tag} DOCK line-up round {round} of {Rounds}: connector {off:0.000} m off the dock line");
            if (off <= MiningScenario.LineUpTolerance || round >= Rounds) return StateOutcome.Completed;
            round++;
            var (a, b) = ShipAxes.SideAxes(context.Plan.Axis);
            sides.Enqueue(a);
            sides.Enqueue(b);
        }
    }
}
