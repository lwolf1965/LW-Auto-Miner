using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Moves the ship sideways onto a line: one short stretch per ship axis across a given one, in at most two rounds.
/// </summary>
internal sealed class SideLineUp
{
    private const int Rounds = 2;

    private readonly FlightContext context;
    private readonly Vector3 axis;
    private readonly Func<Vector3> across;
    private readonly Func<Vector3, Vector3, double, StraightLeg> stretch;
    private readonly string label;
    private readonly Queue<Vector3> sides = new();
    private StraightLeg leg;
    private int round;

    /// <param name="across">The way still to go to the line, in world axes.</param>
    /// <param name="stretch">A stretch along a ship axis, in a world direction, of a length.</param>
    /// <param name="label">For the log.</param>
    public SideLineUp(FlightContext context, Vector3 axis, Func<Vector3> across,
        Func<Vector3, Vector3, double, StraightLeg> stretch, string label)
    {
        this.context = context;
        this.axis = axis;
        this.across = across;
        this.stretch = stretch;
        this.label = label;
    }

    public void Resumed() => leg?.Resumed();

    /// <summary>The end of the stretch now flown, for a button that cuts it short.</summary>
    public void EndHere(string why) => leg?.EndHere(why);

    public StateOutcome Begin() => Next();

    public StateOutcome Tick(double dt)
    {
        StepState step = leg.Tick(dt, context.MotherSpeed);
        return step.Arrived ? Next() : StateOutcome.From(step);
    }

    private StateOutcome Next()
    {
        while (true)
        {
            while (sides.Count > 0)
            {
                Vector3 side = sides.Dequeue();
                Vector3 world = Vector3.Transform(side, ShipAccess.GridTransform(context.Grid).Orientation);
                float distance = Vector3.Dot(across(), world);
                if (Math.Abs(distance) <= MiningScenario.LineUpTolerance) continue;
                float sign = distance > 0 ? 1f : -1f;
                leg = stretch(side * sign, world * sign, Math.Abs(distance));
                return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
            }

            float off = across().Length();
            FlightLog.Info($"{context.Tag} {label} round {round} of {Rounds}: {off:0.000} m off the line");
            if (off <= MiningScenario.LineUpTolerance || round >= Rounds) return StateOutcome.Completed;
            round++;
            (Vector3 a, Vector3 b) = ShipAxes.SideAxes(axis);
            sides.Enqueue(a);
            sides.Enqueue(b);
        }
    }
}
