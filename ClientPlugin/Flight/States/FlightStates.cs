using System;

namespace ClientPlugin.Flight;

/// <summary>Every failure ends the flight from any state.</summary>
internal enum FlightState
{
    Undock, Depart, Turn, Approach, SavePointAlign, TunnelFlight, DrillRemove, DrillCollect, GapTravel, Stuck, BackOff,
    NoseCircle, ReturnToStart, NewLine,
    Align, FindWayHome,
    /// <summary>No longer entered: only old save records have it.</summary>
    HomeTurn,
    /// <summary>No longer entered: the old name of <see cref="TunnelFlight"/>, only old save records have it.</summary>
    TunnelEntry,
    FlyHome, HomeAlign, LineUp, Dock, WaitUnload, Done,
    /// <summary>
    /// Did not move after the disconnect, or lost the link to its home: connecting again. The flight ends there.
    /// </summary>
    Redock
}

/// <summary>Why a flight that ended in the dock did no work: shown after "Done".</summary>
internal enum DoneReason { None, NoRockAtMarker, NoOre, NoOreReached }

/// <summary>What a state says when it is over.</summary>
internal enum FlightSignal
{
    Completed,
    /// <summary>Approach and GapTravel: no rock ahead, so there is nothing to drill.</summary>
    NoRock,
    /// <summary>Drilling and GapTravel: no further forward.</summary>
    Blocked,
    /// <summary>Remove: there is ore ahead of the drills, collect it.</summary>
    OreAhead,
    /// <summary>Collect: no more ore ahead, remove.</summary>
    NoOreAhead,
    /// <summary>Drilling: open space ahead, travel to the next rock.</summary>
    GapAhead,
    /// <summary>Stuck: an escape starts with backing off.</summary>
    Escape,
    /// <summary>BackOff: the escape goes on with the nose circle.</summary>
    Circle,
    /// <summary>An escape is done, drill again.</summary>
    Resume,
    /// <summary>Stuck: no escape method is left but going back.</summary>
    GiveUp,
    /// <summary>The player pressed Dock before the drilling: go home from here.</summary>
    Recall,
    /// <summary>WaitUnload: unloaded, mine again.</summary>
    NextTrip,
    /// <summary>The mother ship moves on the way home: wait for her again.</summary>
    MotherMoved,
    /// <summary>On the way home the miner is connected to the mother ship: a pilot docked it (4 Dec).</summary>
    DockedByHand,
    /// <summary>Approach of a later trip: the save point is reached.</summary>
    AtSavePoint,
    /// <summary>At the save point, the line is used up: pick another one.</summary>
    LineUsedUp,
    /// <summary>NewLine: there is no other line to drill.</summary>
    NoNewLine,
    /// <summary>TunnelFlight: at the place where the last trip stopped, collect from here.</summary>
    AtResumePoint,
    /// <summary>Depart: still at the docked point some time after the disconnect.</summary>
    NotMoving,
    /// <summary>Undock: unlocked, the antenna link to the home is gone.</summary>
    NoHomeLink,
    /// <summary>Undock: unlocked and not steered, the miner moves away.</summary>
    Drifting
}

internal readonly record struct StateOutcome(FlightSignal? Signal, StopReason Failure = StopReason.None, string Detail = null)
{
    public static readonly StateOutcome Running = new(null);
    public static readonly StateOutcome Completed = new(FlightSignal.Completed);
    public static StateOutcome Raise(FlightSignal signal) => new(signal);
    public static StateOutcome Fail(StopReason reason, string detail = null) => new(null, reason, detail);

    /// <summary>For a flight stretch or turn: running, completed or failed.</summary>
    public static StateOutcome From(in StepState step) =>
        step.Failure != StopReason.None ? Fail(step.Failure, step.Detail) : step.Arrived ? Completed : Running;
}

/// <summary>The only place that knows the order of the flight.</summary>
internal static class Transitions
{
    public static FlightState Next(FlightState state, FlightSignal signal) => (state, signal) switch
    {
        (FlightState.Undock, FlightSignal.Completed) => FlightState.Depart,
        // Dock pressed, or the miner taken, while it still waits in the dock for another miner.
        (FlightState.Undock, FlightSignal.Recall) => FlightState.Done,
        (FlightState.Depart, FlightSignal.Completed) => FlightState.Turn,
        (FlightState.Turn, FlightSignal.Completed) => FlightState.Approach,
        (FlightState.Approach, FlightSignal.Completed) => FlightState.DrillRemove,
        (FlightState.Approach, FlightSignal.NoRock) => FlightState.FindWayHome,
        (FlightState.Turn or FlightState.Approach, FlightSignal.Recall) => FlightState.FindWayHome,
        // A later trip: to the save point, line up there, then through the old tunnel.
        (FlightState.Approach, FlightSignal.AtSavePoint) => FlightState.SavePointAlign,
        (FlightState.SavePointAlign, FlightSignal.Completed) => FlightState.TunnelFlight,
        (FlightState.SavePointAlign or FlightState.TunnelFlight, FlightSignal.Recall) => FlightState.FindWayHome,
        // The line is used up and the cargo has room: another line from the save point.
        (FlightState.Align or FlightState.SavePointAlign, FlightSignal.LineUsedUp) => FlightState.NewLine,
        (FlightState.NewLine, FlightSignal.Completed) => FlightState.DrillRemove,
        (FlightState.NewLine, FlightSignal.NoNewLine or FlightSignal.Recall) => FlightState.FindWayHome,
        (FlightState.TunnelFlight, FlightSignal.Completed) => FlightState.DrillRemove,
        (FlightState.TunnelFlight, FlightSignal.AtResumePoint) => FlightState.DrillCollect,
        (FlightState.TunnelFlight, FlightSignal.NoRock) => FlightState.ReturnToStart,
        (FlightState.TunnelFlight, FlightSignal.Blocked) => FlightState.Stuck,
        // Her antenna was powered by the docked miner, or went off: back into the dock before leaving.
        (FlightState.Undock, FlightSignal.NoHomeLink) => FlightState.Redock,
        // It cannot hold itself: back into the dock while it is still next to it.
        (FlightState.Undock, FlightSignal.Drifting) => FlightState.Redock,
        // Held by something: back into the dock. Redock ends the flight itself.
        (FlightState.Depart, FlightSignal.NotMoving) => FlightState.Redock,
        // Still on the way out of the dock: no turn near the mother ship, straight back in.
        (FlightState.Depart, FlightSignal.Recall) => FlightState.HomeAlign,
        (FlightState.DrillRemove, FlightSignal.OreAhead) => FlightState.DrillCollect,
        (FlightState.DrillCollect, FlightSignal.NoOreAhead) => FlightState.DrillRemove,
        (FlightState.DrillRemove or FlightState.DrillCollect, FlightSignal.GapAhead) => FlightState.GapTravel,
        // The next rock is reached: drilling starts in remove, as after the approach.
        (FlightState.GapTravel, FlightSignal.Completed) => FlightState.DrillRemove,
        (FlightState.GapTravel, FlightSignal.NoRock) => FlightState.ReturnToStart,
        (FlightState.GapTravel, FlightSignal.Blocked) => FlightState.Stuck,
        // Completed: the end of the box, or cargo full.
        (FlightState.DrillRemove or FlightState.DrillCollect, FlightSignal.Completed) => FlightState.ReturnToStart,
        (FlightState.DrillRemove or FlightState.DrillCollect, FlightSignal.Blocked) => FlightState.Stuck,
        // The first line of a new flight is mostly mined already: a better place first.
        (FlightState.DrillRemove, FlightSignal.LineUsedUp) => FlightState.NewLine,
        (FlightState.Stuck, FlightSignal.Escape) => FlightState.BackOff,
        (FlightState.Stuck, FlightSignal.GiveUp) => FlightState.ReturnToStart,
        (FlightState.BackOff, FlightSignal.Circle) => FlightState.NoseCircle,
        // A limit during the escape circle is stuck again.
        (FlightState.NoseCircle, FlightSignal.Blocked) => FlightState.Stuck,
        // Drilling always starts again in remove; it changes to collect at once if there is ore ahead.
        (FlightState.BackOff or FlightState.NoseCircle, FlightSignal.Resume) => FlightState.DrillRemove,
        (FlightState.ReturnToStart, FlightSignal.Completed) => FlightState.Align,
        (FlightState.Align, FlightSignal.Completed) => FlightState.FindWayHome,
        (FlightState.FindWayHome, FlightSignal.Completed) => FlightState.FlyHome,
        (FlightState.FlyHome, FlightSignal.Completed) => FlightState.HomeAlign,
        (FlightState.HomeAlign, FlightSignal.Completed) => FlightState.LineUp,
        (FlightState.LineUp, FlightSignal.Completed) => FlightState.Dock,
        (FlightState.Dock, FlightSignal.Completed) => FlightState.WaitUnload,
        // Her dock is somewhere else now: the way home starts again.
        (FlightState.FlyHome or FlightState.HomeAlign or FlightState.LineUp or FlightState.Dock,
            FlightSignal.MotherMoved) => FlightState.FindWayHome,
        // A pilot docked it while it waited or flew home: the flight ends in the dock as after its own docking.
        (FlightState.FindWayHome or FlightState.FlyHome or FlightState.HomeAlign or FlightState.LineUp,
            FlightSignal.DockedByHand) => FlightState.Dock,
        (FlightState.WaitUnload, FlightSignal.NextTrip) => FlightState.Undock,
        (FlightState.WaitUnload, FlightSignal.Completed) => FlightState.Done,
        _ => throw new InvalidOperationException($"no transition from {state} on {signal}")
    };

    /// <summary>The way back to the dock, before the docking itself.</summary>
    public static bool IsWayHome(FlightState state) =>
        state is FlightState.FindWayHome or FlightState.FlyHome or FlightState.HomeAlign or FlightState.LineUp;

    public static bool IsAtRock(FlightState state) =>
        state is FlightState.TunnelFlight or FlightState.TunnelEntry or FlightState.DrillRemove or FlightState.DrillCollect or
            FlightState.GapTravel or FlightState.Stuck or FlightState.BackOff or FlightState.NoseCircle or FlightState.ReturnToStart or FlightState.Align or
            FlightState.NewLine;

    /// <summary>
    /// Her movement does not matter before the way home. From FlyHome to Dock, where the miner flies to the place
    /// where her dock is, it sends the miner back to Find way home.
    /// </summary>
    public static bool AllowsMotherMotion(FlightState state) =>
        state is not (FlightState.FlyHome or FlightState.HomeAlign or FlightState.LineUp or
            FlightState.Dock);

    /// <summary>The states in which the mother ship may be missing from the scan: the miner does not need her there.</summary>
    public static bool MayLoseMother(FlightState state) => IsAtRock(state) || state == FlightState.FindWayHome;
}
