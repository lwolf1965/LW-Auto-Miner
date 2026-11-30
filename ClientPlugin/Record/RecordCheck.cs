using System;
using System.Diagnostics;

namespace ClientPlugin.Record;

/// <summary>
/// One experiment of the recorder: measured, and switched off for this recording if it keeps failing.
/// </summary>
internal sealed class RecordCheck
{
    private const int MaxFailures = 3;
    private readonly string name;
    private int failures, runs;
    private double totalMs, maxMs;

    public RecordCheck(string name) => this.name = name;

    public void Run(Action action, Action<string> report)
    {
        if (failures >= MaxFailures) return;
        long start = Stopwatch.GetTimestamp();
        try
        {
            action();
        }
        catch (Exception e)
        {
            failures++;
            report($"check '{name}' failed ({failures} of {MaxFailures}, then it is off): {e}");
        }
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        runs++;
        totalMs += ms;
        maxMs = Math.Max(maxMs, ms);
    }

    public string TakeCost()
    {
        string text = FormattableString.Invariant(
            $"{name}: runs={runs} avg={(runs == 0 ? 0 : totalMs / runs):0.00} ms max={maxMs:0.00} ms{(failures >= MaxFailures ? " OFF" : "")}");
        runs = 0;
        totalMs = maxMs = 0;
        return text;
    }
}
