using System;

namespace ClientPlugin.Flight;

/// <summary>How long one piece of repeated work takes on the game thread, for the log.</summary>
internal sealed class CostMeter
{
    private int count;
    private double total, longest;

    public void Add(TimeSpan time)
    {
        count++;
        total += time.TotalMilliseconds;
        longest = Math.Max(longest, time.TotalMilliseconds);
    }

    public void Reset() => (count, total, longest) = (0, 0, 0);

    public string Describe() => FormattableString.Invariant(
        $"count={count} average={(count == 0 ? 0 : total / count):0.00} ms longest={longest:0.00} ms total={total:0} ms");
}
