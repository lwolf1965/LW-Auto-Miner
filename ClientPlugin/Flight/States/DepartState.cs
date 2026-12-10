using System.Collections.Generic;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal sealed class DepartState : IFlightState
{
    private readonly FlightContext context;
    private readonly NotMovingRule notMoving = new();
    private StraightLeg leg;

    public DepartState(FlightContext context) => this.context = context;

    public string Status => FlightText.Travelling(leg?.Along ?? 0, MiningScenario.Departure.Length);

    public StatusLight Light => StatusLights.Travel;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter()
    {
        CubeGridComponent grid = context.Grid;
        // A ship held to the world gets no thrust.
        if (grid.Entity.Data.Has<ConnectedToStaticEntity>()) return StateOutcome.Fail(StopReason.NoThrust);
        Vector3 direction = DepartureDirection(grid);
        CubeGridComponent mother = context.Plan.Mother.Grid;
        HashSet<CubeGridComponent> own = ShipAccess.ShipGrids(grid);
        if (own.Contains(mother))
        {
            // Still listed as one ship: ignore only the miner itself, or docked ships would be invisible to the rays.
            FlightLog.Warn($"{context.Tag} is still grouped with the mother ship after the disconnect");
            own = [grid];
        }
        FlightLog.Info($"{context.Tag} free of the dock, speed={ShipAccess.Velocity(grid).Length():0.000}; " +
                       $"own grids ignored by the obstacle rays: {own.Count}");
        context.LogHolds("DEPART free of the dock");
        own.Add(mother); // leaving the dock, the mother ship is not an obstacle
        // Rock above the pad (M1, 9 Dec: 21 m): the leg stops short of it, with room to turn, and does not fail.
        ShipAccess.TryBoxSize(grid, out Vector3 size);
        double standOff = size.Length() * 0.5 + MiningScenario.DepartRockGap;
        leg = new StraightLeg(context.Tag, context.Input, new ObstacleCheck(context.Session, grid, own),
            context.Plan.Axis, direction, MiningScenario.Departure, rockStandOff: standOff);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    /// <summary>The departure axis of the plan, in world directions.</summary>
    private Vector3 DepartureDirection(CubeGridComponent grid) =>
        Vector3.Transform(context.Plan.Axis, ShipAccess.GridTransform(grid).Orientation);

    public StateOutcome Tick(double dt)
    {
        context.LogHomeLink(); // log only: a later drop shows whether the check at the connector is long enough
        if (context.Recalled) leg.EndHere("dock button");
        else if (HeldAtTheDock(dt)) return StateOutcome.Raise(FlightSignal.NotMoving);
        StepState step = leg.Tick(dt, context.MotherSpeed);
        return step.Arrived && context.Recalled ? StateOutcome.Raise(FlightSignal.Recall) : StateOutcome.From(step);
    }

    private bool HeldAtTheDock(double dt)
    {
        if (notMoving.Looked) return false;
        double moved = (context.PivotNow() - context.HomePlace().Pivot).Length();
        bool held = notMoving.Held(dt, moved);
        if (held)
            FlightLog.Warn($"{context.Tag} DEPART not moving: {moved:0.000} m from the docked point after " +
                           $"{NotMovingRule.Seconds:0} s");
        return held;
    }
}
