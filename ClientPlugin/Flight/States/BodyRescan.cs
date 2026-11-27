namespace ClientPlugin.Flight;

/// <summary>Looks for more asteroid bodies while the ship moves in rock, a few rays at a time.</summary>
internal sealed class BodyRescan
{
    private const double Interval = 1;
    private const int RaysPerScan = 100;

    private double age;

    /// <summary>A due scan waits while <paramref name="allowed"/> is false.</summary>
    public void Tick(VoxelBodies bodies, double dt, bool allowed = true)
    {
        age += dt;
        if (!allowed || age < Interval) return;
        age = 0;
        bodies.Scan(RaysPerScan);
    }
}
