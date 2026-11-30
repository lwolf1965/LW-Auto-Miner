using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Record;

internal static class RecordMath
{
    /// <summary>0 inside the box.</summary>
    public static double DistanceToBox(Vector3D point, Vector3D centre, Vector3D size)
    {
        double x = Math.Max(0, Math.Abs(point.X - centre.X) - size.X / 2);
        double y = Math.Max(0, Math.Abs(point.Y - centre.Y) - size.Y / 2);
        double z = Math.Max(0, Math.Abs(point.Z - centre.Z) - size.Z / 2);
        return Math.Sqrt(x * x + y * y + z * z);
    }
}

/// <summary>
/// Starts as soon as wanted, ends after a whole grace time unwanted, so a short break does not split a recording.
/// </summary>
internal sealed class RecordWindow
{
    private readonly double graceSeconds;
    private double idle;

    public RecordWindow(double graceSeconds) => this.graceSeconds = graceSeconds;

    public bool Open { get; private set; }

    public bool Step(bool wanted, double seconds)
    {
        if (wanted)
        {
            Open = true;
            idle = 0;
        }
        else if (Open)
        {
            idle += seconds;
            if (idle >= graceSeconds) Open = false;
        }
        return Open;
    }
}
