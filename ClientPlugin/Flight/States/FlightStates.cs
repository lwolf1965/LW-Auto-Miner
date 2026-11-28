namespace ClientPlugin.Flight;

/// <summary>Every failure ends the flight from any state.</summary>
internal enum FlightState
{
    Undock, Depart, Turn, Approach, DrillRemove, DrillCollect, GapTravel, Stuck, BackOff, NoseCircle, ReturnToStart,
    Align, FindWayHome, HomeTurn, FlyHome, HomeAlign, LineUp, Dock, WaitUnload, Done
}

/// <summary>Why a flight that ended in the dock did no work: shown after "Done".</summary>
internal enum DoneReason { None, NoRockAtMarker, NoOre }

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
    MotherMoved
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
        (FlightState.Depart, FlightSignal.Completed) => FlightState.Turn,
        (FlightState.Turn, FlightSignal.Completed) => FlightState.Approach,
        (FlightState.Approach, FlightSignal.Completed) => FlightState.DrillRemove,
        (FlightState.Approach, FlightSignal.NoRock) => FlightState.FindWayHome,
        (FlightState.Turn or FlightState.Approach, FlightSignal.Recall) => FlightState.FindWayHome,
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
        (FlightState.Stuck, FlightSignal.Escape) => FlightState.BackOff,
        (FlightState.Stuck, FlightSignal.GiveUp) => FlightState.ReturnToStart,
        (FlightState.BackOff, FlightSignal.Circle) => FlightState.NoseCircle,
        // A limit during the escape circle is stuck again.
        (FlightState.NoseCircle, FlightSignal.Blocked) => FlightState.Stuck,
        // Drilling always starts again in remove; it changes to collect at once if there is ore ahead.
        (FlightState.BackOff or FlightState.NoseCircle, FlightSignal.Resume) => FlightState.DrillRemove,
        (FlightState.ReturnToStart, FlightSignal.Completed) => FlightState.Align,
        (FlightState.Align, FlightSignal.Completed) => FlightState.FindWayHome,
        (FlightState.FindWayHome, FlightSignal.Completed) => FlightState.HomeTurn,
        (FlightState.HomeTurn, FlightSignal.Completed) => FlightState.FlyHome,
        (FlightState.FlyHome, FlightSignal.Completed) => FlightState.HomeAlign,
        (FlightState.HomeAlign, FlightSignal.Completed) => FlightState.LineUp,
        (FlightState.LineUp, FlightSignal.Completed) => FlightState.Dock,
        (FlightState.Dock, FlightSignal.Completed) => FlightState.WaitUnload,
        // Her dock is somewhere else now: the way home starts again.
        (FlightState.HomeTurn or FlightState.FlyHome or FlightState.HomeAlign or FlightState.LineUp or FlightState.Dock,
            FlightSignal.MotherMoved) => FlightState.FindWayHome,
        (FlightState.WaitUnload, FlightSignal.NextTrip) => FlightState.Undock,
        (FlightState.WaitUnload, FlightSignal.Completed) => FlightState.Done,
        _ => throw new System.InvalidOperationException($"no transition from {state} on {signal}")
    };

    public static bool IsAtRock(FlightState state) =>
        state is FlightState.DrillRemove or FlightState.DrillCollect or FlightState.GapTravel or FlightState.Stuck or
            FlightState.BackOff or FlightState.NoseCircle or FlightState.ReturnToStart or FlightState.Align;

    /// <summary>
    /// Her movement does not matter before the way home. From HomeTurn to Dock, where the miner flies to the place
    /// where her dock is, it sends the miner back to Find way home.
    /// </summary>
    public static bool AllowsMotherMotion(FlightState state) =>
        state is not (FlightState.HomeTurn or FlightState.FlyHome or FlightState.HomeAlign or FlightState.LineUp or
            FlightState.Dock);

    /// <summary>The states in which the mother ship may be missing from the scan: the miner does not need her there.</summary>
    public static bool MayLoseMother(FlightState state) => IsAtRock(state) || state == FlightState.FindWayHome;
}
