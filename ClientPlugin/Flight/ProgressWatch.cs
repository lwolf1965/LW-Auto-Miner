namespace ClientPlugin.Flight;

/// <summary>Says when a ship has not got any further for too long.</summary>
internal sealed class ProgressWatch
{
    private readonly double distance;
    private readonly double limit;
    private double mark;

    /// <summary>
    /// <paramref name="distance"/> m beyond the last mark is progress; it may take <paramref name="limit"/> s.
    /// </summary>
    public ProgressWatch(double distance, double limit)
    {
        this.distance = distance;
        this.limit = limit;
    }

    public double Seconds { get; private set; }

    public double Furthest { get; private set; }

    /// <summary>True when the time is up without progress.</summary>
    public bool Stalled(double along, double dt)
    {
        if (along > Furthest) Furthest = along;
        if (along >= mark + distance)
        {
            mark = along;
            Seconds = 0;
            return false;
        }
        Seconds += dt;
        return Seconds >= limit;
    }
}
