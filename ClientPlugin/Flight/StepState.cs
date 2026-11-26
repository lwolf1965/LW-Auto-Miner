namespace ClientPlugin.Flight;

/// <summary>What one step of a flight stretch says: still going, arrived, or failed with a reason.</summary>
internal readonly record struct StepState(bool Arrived, StopReason Failure = StopReason.None, string Detail = null)
{
    public static readonly StepState Running = new(false);
    public static readonly StepState Done = new(true);
    public static StepState Fail(StopReason reason, string detail = null) => new(false, reason, detail);
}
