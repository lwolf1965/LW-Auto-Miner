using System;

namespace ClientPlugin.Flight;

/// <summary>One state of the flight. A new object is made each time the state is entered.</summary>
internal interface IFlightState
{
    string Status { get; }

    /// <summary>Called once. It may already end the state.</summary>
    StateOutcome Enter();

    StateOutcome Tick(double dt);

    /// <summary>Null: the state is over at once and has no light.</summary>
    StatusLight Light { get; }

    /// <summary>After a world save: the ship may have stopped.</summary>
    void Resumed() { }

    /// <summary>The state is left before it is over: undo what would stay on.</summary>
    void Abandon() { }
}

/// <summary>
/// Enters and ticks the states and follows <see cref="Transitions"/>. It knows nothing about the game.
/// </summary>
internal sealed class FlightMachine
{
    private const int MaxChain = 8; // states that end the moment they are entered; more means a loop

    private readonly Func<FlightState, IFlightState> create;
    private readonly Action<FlightState, FlightSignal, FlightState> changed;
    private IFlightState current;

    public FlightMachine(Func<FlightState, IFlightState> create,
        Action<FlightState, FlightSignal, FlightState> changed = null)
    {
        this.create = create;
        this.changed = changed;
    }

    public FlightState State { get; private set; }
    public string Status => current?.Status;
    public StatusLight Light => State == FlightState.Done ? null : current?.Light;

    public void Resumed()
    {
        if (State != FlightState.Done) current?.Resumed();
    }

    public StateOutcome Start(FlightState first) => Follow(Enter(first));

    /// <summary>Something outside the state ends it.</summary>
    public StateOutcome Interrupt(FlightSignal signal)
    {
        if (State == FlightState.Done) return StateOutcome.Completed;
        Abandon();
        return Follow(StateOutcome.Raise(signal));
    }

    /// <summary>The state is left before it is over, also when the whole flight ends.</summary>
    public void Abandon()
    {
        if (State != FlightState.Done) current?.Abandon();
    }

    public StateOutcome Tick(double dt) => State == FlightState.Done ? StateOutcome.Completed : Follow(current.Tick(dt));

    private StateOutcome Enter(FlightState state)
    {
        State = state;
        if (state == FlightState.Done) return StateOutcome.Completed;
        current = create(state);
        return current.Enter();
    }

    private StateOutcome Follow(StateOutcome outcome)
    {
        for (int i = 0; i < MaxChain; i++)
        {
            if (outcome.Failure != StopReason.None) return outcome;
            if (State == FlightState.Done) return StateOutcome.Completed;
            if (outcome.Signal is not { } signal) return StateOutcome.Running;
            FlightState next = Transitions.Next(State, signal);
            changed?.Invoke(State, signal, next);
            outcome = Enter(next);
        }
        throw new InvalidOperationException("the flight states do not settle, now in " + State);
    }
}
