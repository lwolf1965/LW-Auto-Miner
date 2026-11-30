using System.Diagnostics;

namespace ClientPlugin.Flight;

/// <summary>Between seconds and the ticks of <see cref="Stopwatch.GetTimestamp"/>. Pure.</summary>
internal static class TickTime
{
    public static long Ticks(double seconds) => (long)(seconds * Stopwatch.Frequency);

    public static double Seconds(long ticks) => ticks / (double)Stopwatch.Frequency;
}
