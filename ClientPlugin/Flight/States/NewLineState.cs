using System;
using System.Collections.Generic;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// At the start of a used-up line (or at the first save point, on a later trip), with room in the cargo: counts the ore
/// on all places not drilled yet. To the one with the most it moves straight, if the way is clear, then forward one
/// collect radius to see that there is room there too, and drilling starts. Without enough ore, or with the way
/// blocked, the miner goes back to the first save point and home.
/// </summary>
internal sealed class NewLineState : IFlightState
{
    private enum Part { Search, Sideways, Via, Forward, Back, SidewaysBack, ToGate }

    private readonly FlightContext context;
    private Part part;
    private LineSearch search;
    private LineCandidate chosen;
    private PlaceMove move;
    private WayToGate toGate;
    private FlightSignal ending;        // what is raised at the first save point
    private bool recalledInMove;
    private Vector3D sidewaysStart, forwardStart;
    // Where the ship stood at the end of each move since the start, for the way back: the last one first.
    private readonly List<Vector3D> trail = new();
    private readonly Queue<Vector3D> viaTargets = new();

    public NewLineState(FlightContext context) => this.context = context;

    private DrillRun Run => context.Drill;

    public string Status => part switch
    {
        Part.Search => FlightText.Turning,
        Part.ToGate => FlightText.BackingOut(0, Run.Plan.Length),
        _ => FlightText.Travelling(Math.Max(0, move?.Along ?? 0), chosen.Point.Plan.Length)
    };

    public StatusLight Light => StatusLights.Travel;

    public void Resumed()
    {
        move?.Resumed();
        toGate?.Resumed();
    }

    public StateOutcome Enter()
    {
        // A later trip comes here without a drilling: the first line's is made, for the way home.
        if (context.Drill == null) context.BeginDrillAtSavePoint(context.Lines.First);
        Run.Drills.Stop();
        context.Input.Write(Vector3.Zero);
        context.Lines.Route.Arrived(Run.SideShift); // the ship is at the start of that drilling
        if (context.Recalled) return GoHome(FlightSignal.Recall, "dock button");

        FlightLog.Info($"{context.Tag} NEWLINE search: line {context.Lines.Count} ({context.Lines.Current.Name}) " +
                       "is used up");
        search = LineSearch.Begin(context);
        if (search == null) return GiveUp("the search cannot run");
        part = Part.Search;
        return StateOutcome.Running;
    }

    public StateOutcome Tick(double dt)
    {
        if (context.Recalled && part is Part.Sideways or Part.Via or Part.Forward) return RecallInMove();
        return part switch
        {
            Part.Search => TickSearch(),
            Part.Sideways => TickSideways(dt),
            Part.Via => TickVia(dt),
            Part.Forward => TickForward(dt),
            Part.Back => TickBack(dt),
            Part.SidewaysBack => TickSidewaysBack(dt),
            _ => AtGate(toGate.Tick(dt))
        };
    }

    private StateOutcome TickSearch()
    {
        context.Input.Write(Vector3.Zero);
        if (context.Recalled) return GoHome(FlightSignal.Recall, "dock button");
        if (!search.Step()) return StateOutcome.Running;
        chosen = search.Pick();
        return chosen == null
            ? GiveUp($"no waiting place has {context.Settings.MinCells} ore cells in reach")
            : MoveToPlace();
    }

    /// <summary>The move to the chosen place, if neither the asteroid data nor the rays see anything in the way.</summary>
    private StateOutcome MoveToPlace()
    {
        sidewaysStart = ShipAccess.ShipTransform(context.Grid).Position;
        trail.Clear();
        trail.Add(sidewaysStart);
        Vector3 way = WorldMath.Offset(sidewaysStart, chosen.Point.Start.Position);
        RockPathReport rock = RockPath.Check(context, Run.Bodies.Found, way);
        Sighting seen = new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid })
            .Find(PlaceMove.AxisFor(context, way), Vector3.Normalize(way), way.Length());
        string rays = seen.InTheWay is { } hit ? $"'{hit.Name}' at {hit.Distance:0.00} m" : "clear";
        FlightLog.Info($"{context.Tag} PATH to {chosen.Place.Name}, {way.Length():0.00} m: data {rock.Describe()}; " +
                       $"rays {rays}");
        if (!rock.Clear || seen.InTheWay != null)
        {
            // The ship stands at the rock: back out along the line until there is room, across, and forward again.
            ViaPlan via = ViaRoute.Find(context, chosen.Point.Start.Position, chosen.Point.Line, chosen.Place.Name);
            if (via != null) return StartVia(via);
            context.Lines.Block(chosen.Place);
            return NextPlace($"the way to {chosen.Place.Name} is blocked");
        }
        return Fly(Move(way, $"to {chosen.Place.Name}"), Part.Sideways);
    }

    private StateOutcome StartVia(ViaPlan via)
    {
        viaTargets.Clear();
        viaTargets.Enqueue(via.Retreat);
        viaTargets.Enqueue(via.Across);
        viaTargets.Enqueue(chosen.Point.Start.Position);
        return NextViaLeg();
    }

    private StateOutcome NextViaLeg()
    {
        while (viaTargets.Count > 0)
        {
            Vector3D target = viaTargets.Dequeue();
            Vector3 way = WayTo(target);
            if (way.Length() < MiningScenario.NewLineShort / 2) continue;
            return Fly(Move(way, $"via free space to {chosen.Place.Name}, {viaTargets.Count + 1} moves left"), Part.Via);
        }
        return StartForward();
    }

    private StateOutcome TickVia(double dt)
    {
        StepState travel = move.Tick(dt);
        if (PlaceMove.IsNoRoom(travel.Failure)) return NoRoom($"move via free space failed ({travel.Failure})");
        if (travel.Failure != StopReason.None) return StateOutcome.From(travel);
        if (!travel.Arrived) return StateOutcome.Running;
        if (move.FellShort) return NoRoom("a move via free space ended short");
        if (viaTargets.Count == 0) return StartForward();
        trail.Add(ShipAccess.ShipTransform(context.Grid).Position);
        return NextViaLeg();
    }

    private PlaceMove Move(Vector3 way, string label) => new(context, way, chosen.Point.Start.Orientation, label);

    private StateOutcome Fly(PlaceMove next, Part then)
    {
        move = next;
        if (!move.TryBegin()) return StateOutcome.Fail(StopReason.NoThrust);
        part = then;
        return StateOutcome.Running;
    }

    private StateOutcome TickSideways(double dt)
    {
        StepState travel = move.Tick(dt);
        if (PlaceMove.IsNoRoom(travel.Failure)) return NoRoom($"sideways move failed ({travel.Failure})");
        if (travel.Failure != StopReason.None) return StateOutcome.From(travel);
        if (!travel.Arrived) return StateOutcome.Running;
        return move.FellShort ? NoRoom("the sideways move ended short") : StartForward();
    }

    private StateOutcome StartForward()
    {
        IReadOnlyList<DrillBall> balls = Ship.Of(context.Miner).Drills.Balls(DrillMode.Collect);
        if (balls == null) return NoRoom("the drill cuts cannot be read");
        forwardStart = ShipAccess.ShipTransform(context.Grid).Position;
        double step = balls[0].Radius;
        // The drills remove on the way: rock at the start of the line is cut, not a reason to give up at once.
        if (!Run.Drills.TryStart(DrillMode.Remove)) return NoRoom("the drills did not start");
        FlightLog.Info($"{context.Tag} NEWLINE forward {step:0.00} m to check the room, drills on Remove");
        return Fly(Move(chosen.Point.Line.Times(step), "forward"), Part.Forward);
    }

    private StateOutcome TickForward(double dt)
    {
        StepState travel = move.Tick(dt);
        if (PlaceMove.IsNoRoom(travel.Failure)) return NoRoom($"forward move failed ({travel.Failure})");
        if (travel.Failure != StopReason.None) return StateOutcome.From(travel);
        if (!travel.Arrived) return StateOutcome.Running;
        return move.FellShort ? NoRoom("no room on the new line") : Begin();
    }

    /// <summary>The new line becomes the drill line; its drilling counts from beside the first save point.</summary>
    private StateOutcome Begin()
    {
        Run.Drills.Stop(); // DrillRemove starts them again
        context.UseLine(chosen);
        FlightLog.Info($"{context.Tag} NEWLINE line {context.Lines.Count} ({chosen.Place.Name}) begins at " +
                       $"depth={Run.Depth:0.000}, {Run.DescribeDrift()}");
        OreLeft.Log(context, Run, "at drill start");
        return StateOutcome.Completed;
    }

    private StateOutcome NoRoom(string why)
    {
        context.Lines.Block(chosen.Place);
        return StartBack(why);
    }

    private StateOutcome RecallInMove()
    {
        recalledInMove = true;
        return StartBack("dock button");
    }

    /// <summary>Out of a move that was not finished, the way it came: first back to the new line's start.</summary>
    private StateOutcome StartBack(string why)
    {
        FlightLog.Info($"{context.Tag} NEWLINE {chosen.Place.Name} given up: {why}; going back");
        context.Input.Write(Vector3.Zero);
        Run.Drills.Stop();
        if (part != Part.Forward) return StartSidewaysBack();

        Vector3 way = WayTo(forwardStart);
        return way.Length() < MiningScenario.NewLineShort / 2
            ? StartSidewaysBack()
            : Fly(Move(way, "back from forward"), Part.Back);
    }

    private StateOutcome TickBack(double dt)
    {
        StepState travel = move.Tick(dt);
        if (travel.Failure != StopReason.None) return StateOutcome.From(travel);
        return travel.Arrived ? StartSidewaysBack() : StateOutcome.Running;
    }

    /// <summary>Back through the places the ship came from, the nearest first, then the check at the line start.</summary>
    private StateOutcome StartSidewaysBack()
    {
        while (trail.Count > 0)
        {
            Vector3D target = trail[^1];
            trail.RemoveAt(trail.Count - 1);
            Vector3 way = WayTo(target);
            if (way.Length() < MiningScenario.NewLineShort / 2) continue;
            return Fly(Move(way, "back from sideways"), Part.SidewaysBack);
        }
        return BackAtTheLineStart();
    }

    private Vector3 WayTo(Vector3D point) => WorldMath.Offset(ShipAccess.ShipTransform(context.Grid).Position, point);

    private StateOutcome TickSidewaysBack(double dt)
    {
        StepState travel = move.Tick(dt);
        if (travel.Failure != StopReason.None) return StateOutcome.From(travel);
        return travel.Arrived ? StartSidewaysBack() : StateOutcome.Running;
    }

    private StateOutcome BackAtTheLineStart()
    {
        double off = WayTo(sidewaysStart).Length();
        FlightLog.Info($"{context.Tag} NEWLINE back where the move began: {off:0.000} m from it");
        if (off > MiningScenario.NewLineShort) return StateOutcome.Fail(StopReason.Blocked);
        return recalledInMove || context.Recalled
            ? GoHome(FlightSignal.Recall, "dock button")
            : NextPlace($"no room on the way to {chosen.Place.Name}");
    }

    /// <summary>The place cannot be reached (it is blocked now): skip it and look for the next one.</summary>
    private StateOutcome NextPlace(string why)
    {
        FlightLog.Info($"{context.Tag} NEWLINE skipping {chosen.Place.Name}: {why}; looking for the next place");
        search = LineSearch.Begin(context);
        if (search == null) return GiveUp("the search cannot run");
        part = Part.Search;
        return StateOutcome.Running;
    }

    private StateOutcome GiveUp(string why)
    {
        context.Lines.Close();
        Run.LineUsedUp = true; // also for a drilling made only to go back along
        return GoHome(FlightSignal.NoNewLine, why);
    }

    private StateOutcome GoHome(FlightSignal signal, string why)
    {
        ending = signal;
        part = Part.ToGate;
        context.Input.Write(Vector3.Zero);
        FlightLog.Info($"{context.Tag} NEWLINE going home ({why}), first to the first save point");
        toGate = new WayToGate(context, Run.Start.Orientation);
        return AtGate(toGate.Begin());
    }

    private StateOutcome AtGate(StateOutcome outcome) =>
        outcome.Signal == FlightSignal.Completed ? StateOutcome.Raise(ending) : outcome;
}
