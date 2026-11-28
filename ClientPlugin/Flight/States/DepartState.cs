using System.Collections.Generic;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

internal sealed class DepartState : IFlightState
{
    private readonly FlightContext context;
    private StraightLeg leg;

    public DepartState(FlightContext context) => this.context = context;

    public string Status => FlightText.Travelling(leg?.Along ?? 0, MiningScenario.Departure.Length);

    public StatusLight Light => StatusLights.Travel;

    public void Resumed() => leg?.Resumed();

    public StateOutcome Enter()
    {
        var grid = context.Grid;
        // A ship held to the world gets no thrust.
        if (grid.Entity.Data.Has<ConnectedToStaticEntity>()) return StateOutcome.Fail(StopReason.NoThrust);

        var direction = Vector3.Transform(context.Plan.Axis, ShipAccess.Transform(grid).Orientation);
        var mother = context.Plan.Mother.Grid;
        var own = ShipAccess.ShipGrids(grid);
        if (own.Contains(mother))
        {
            // Still listed as one ship: ignore only the miner itself, or docked ships would be invisible to the rays.
            FlightLog.Warn($"{context.Tag} is still grouped with the mother ship after the disconnect");
            own = new HashSet<CubeGridComponent> { grid };
        }
        FlightLog.Info($"{context.Tag} free of the dock, speed={ShipAccess.Velocity(grid).Length():0.000}; " +
                       $"own grids ignored by the obstacle rays: {own.Count}");
        own.Add(mother); // leaving the dock, the mother ship is not an obstacle
        leg = new StraightLeg(context.Tag, context.Input, new ObstacleCheck(context.Session, grid, own),
            context.Plan.Axis, direction, MiningScenario.Departure, rockStandOff: null);
        return leg.TryBegin() ? StateOutcome.Running : StateOutcome.Fail(StopReason.NoThrust);
    }

    public StateOutcome Tick(double dt)
    {
        if (context.Recalled) leg.EndHere("dock button");
        var step = leg.Tick(dt, context.MotherSpeed);
        return step.Arrived && context.Recalled ? StateOutcome.Raise(FlightSignal.Recall) : StateOutcome.From(step);
    }
}
