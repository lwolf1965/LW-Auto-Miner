using System;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Waits where it is until there is an antenna link to the mother ship and she has stopped, then looks along the
/// straight way home. Something in the way stops the flight.
/// </summary>
internal sealed class FindWayHomeState : IFlightState
{
    private readonly FlightContext context;
    private readonly WayHomeWatch watch = new();
    private WayHomeWait? shown;
    private bool linkFailed;

    public FindWayHomeState(FlightContext context) => this.context = context;

    public string Status => shown switch
    {
        WayHomeWait.NoSignal => FlightText.FindWayHomeNoSignal,
        WayHomeWait.MotherMoving => FlightText.FindWayHomeMotherMoving,
        _ => FlightText.FindWayHome
    };

    public StatusLight Light => StatusLights.Waiting;

    public StateOutcome Enter()
    {
        context.Input.Write(Vector3.Zero);
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        context.Input.Check();
        context.Input.Write(Vector3.Zero); // the dampeners hold the ship while it waits
        var linked = context.MotherSeen && Linked();
        var wait = watch.Update(linked, context.RealMotherSpeed, dt);
        if (wait != shown)
        {
            shown = wait;
            FlightLog.Info($"{context.Tag} WAYHOME {wait}: mother seen={context.MotherSeen}, link={linked}, " +
                           $"mother speed={(context.MotherSeen ? context.RealMotherSpeed.ToString("0.000") : "unknown")}" +
                           (context.MotherSeen ? $", {context.DescribeHomeMove()}" : ""));
        }
        return wait == WayHomeWait.Ready ? CheckWay() : StateOutcome.Running;
    }

    /// <summary>A link that cannot be read counts as no link.</summary>
    private bool Linked()
    {
        try
        {
            return context.Session.SessionComponents.Single<AntennaConnectionsSessionComponent>()
                .IsConnected(context.Grid.Entity, context.Plan.Mother.Grid.Entity);
        }
        catch (Exception e)
        {
            if (!linkFailed) FlightLog.Warn($"{context.Tag} WAYHOME the antenna link cannot be read: {e}");
            linkFailed = true;
            return false;
        }
    }

    private StateOutcome CheckWay()
    {
        var way = (Vector3)(context.HomePoint() - ShipAccess.BoxCentre(context.Grid));
        var length = way.Length();
        if (length < MiningScenario.HomeSkipDistance) return StateOutcome.Completed;
        var direction = way / length;
        var local = Vector3.Transform(direction, Quaternion.Inverse(ShipAccess.Transform(context.Grid).Orientation));
        var face = ShipAxes.NearestAxis(local).Axis;
        var seen = new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid }).Find(face, direction, length);
        if (seen.InTheWay is { } hit)
        {
            FlightLog.Info($"{context.Tag} WAYHOME blocked: '{hit.Name}' at {hit.Distance:0.0} of {length:0.0} m, parts: {hit.Parts}");
            return StateOutcome.Fail(StopReason.Obstacle, FlightText.Obstacle(hit.Name));
        }
        FlightLog.Info($"{context.Tag} WAYHOME clear: {length:0.0} m, {context.DescribeHomeMove()}");
        return StateOutcome.Completed;
    }
}
