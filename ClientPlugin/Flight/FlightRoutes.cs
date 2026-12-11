using System.Collections.Generic;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The room one flight needs from the other miners: the line it still has to fly, from the middle of the ship box,
/// and the deposit box while it flies to it or works in it.
/// </summary>
internal sealed class FlightRoutes
{
    private readonly FlightContext context;

    public FlightRoutes(FlightContext context) => this.context = context;

    /// <summary>What the flight holds in a state; null: nothing, it is or waits in its dock.</summary>
    public Claim For(FlightState state) => state switch
    {
        FlightState.Undock => context.Home == null ? null : Outbound(departing: true) with { Yielding = true },
        FlightState.Depart => Outbound(departing: true),
        FlightState.Turn or FlightState.Approach or FlightState.SavePointAlign or FlightState.TunnelFlight =>
            Outbound(departing: false),
        FlightState.DrillRemove or FlightState.DrillCollect or FlightState.GapTravel or FlightState.Stuck or
            FlightState.BackOff or FlightState.NoseCircle or FlightState.ReturnToStart or FlightState.Align or
            FlightState.NewLine => Make(new[] { Centre }, WorkArea),
        FlightState.FindWayHome => context.Home == null ? Make(new[] { Centre }) : Home(),
        FlightState.FlyHome or FlightState.HomeAlign => Home(),
        FlightState.LineUp or FlightState.Dock or FlightState.Redock => Returning(new List<Vector3D> { Centre, DockCentre }),
        _ => null
    };

    /// <summary>Out of the dock, through the save point on a later trip, to the deposit.</summary>
    public Claim Outbound(bool departing)
    {
        List<Vector3D> path = new() { Centre };
        if (departing) path.Add(DepartureEnd);
        // On the way there the ship passes the save point.
        Vector3D goal = context.SavePoint?.Gate ?? context.Target.Position;
        if (context.Plan.Level) AddLevel(path, path[path.Count - 1], goal);
        if (context.SavePoint != null) path.Add(context.SavePoint.Gate);
        path.Add(context.Target.Position);
        return Make(path, DepositBox);
    }

    /// <summary>To the point straight out from the dock and into it.</summary>
    public Claim Home()
    {
        List<Vector3D> path = new() { Centre };
        if (context.Plan.Level && FlyHomeState.IsFarFromHome(context)) AddLevel(path, Centre, context.HomePoint());
        path.Add(context.HomePoint());
        path.Add(DockCentre);
        return Returning(path);
    }

    /// <summary>The room of a miner on its way home, with the way it has still to fly.</summary>
    private Claim Returning(List<Vector3D> path)
    {
        double length = 0;
        for (int i = 1; i < path.Count; i++) length += (path[i] - path[i - 1]).Length();
        return Make(path) with { Remaining = length };
    }

    /// <summary>The corners of the way of a miner with its drills down: above the start and above the goal.</summary>
    private void AddLevel(List<Vector3D> path, Vector3D from, Vector3D goal)
    {
        Vector3 up = LevelTravel.Up(context);
        Vector3 dock = WorldMath.Offset(from, context.Home == null ? from : context.HomePoint());
        double climb = LevelRoute.Climb(dock, WorldMath.Offset(from, context.Target.Position), up,
            MiningScenario.LevelHeight);
        Vector3D top = from + up.Times(climb);
        path.Add(top);
        path.Add(top + LevelRoute.Across(WorldMath.Offset(from, goal), up));
    }

    private Vector3D Centre => ShipAccess.BoxCentre(context.Grid);

    private Vector3D DockCentre => context.Home.BoxCentreOut(FlightContext.GridPoseOf(context.Plan.Mother.Grid), 0);

    /// <summary>Before the miner leaves, there is no dock record yet: straight out from where it is.</summary>
    private Vector3D DepartureEnd => context.Home != null
        ? context.HomePoint()
        : Centre + Vector3.Transform(context.Plan.Axis, ShipAccess.GridTransform(context.Grid).Orientation)
            .Times(MiningScenario.Departure.Length);

    /// <summary>At work the miner holds the ship and the rock around it, not the whole deposit box.</summary>
    private WorldBox? WorkArea => TrafficRules.Near(DepositBox, Centre, TrafficRules.WorkReach);

    private WorldBox DepositBox => new(context.Target.Position, context.Target.BoxSize);

    /// <summary>Half the diagonal of the ship box.</summary>
    private double Radius
    {
        get
        {
            DEntityContext data = context.Grid.Entity.Data;
            return data.Has<BoundingBoxData>() ? data.Get<BoundingBoxData>().BoundingBox.Size.Length() / 2 : 0;
        }
    }

    private Claim Make(IReadOnlyList<Vector3D> path, WorldBox? work = null) =>
        new(context.Tag, context.Miner.Name, Radius, path, work) { Key = context.Key };
}
