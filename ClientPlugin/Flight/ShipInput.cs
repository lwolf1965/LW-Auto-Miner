using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>The thrust input of one flight: remembers what was written, to see whether something else changes it.</summary>
internal sealed class ShipInput
{
    private const int LoggedDifferences = 20;
    private readonly string tag;
    private bool written;

    public ShipInput(string tag, CubeGridComponent grid)
    {
        this.tag = tag;
        Grid = grid;
    }

    public CubeGridComponent Grid { get; }
    public Vector3 LastWritten { get; private set; }
    public int Differences { get; private set; }

    public void Write(Vector3 movement)
    {
        ShipAccess.WriteMovement(Grid, movement);
        Remember(movement);
    }

    /// <summary>A turn has no thrust input.</summary>
    public bool WriteTurn(Vector3 localAngularVelocity)
    {
        if (!ShipAccess.WriteTurn(Grid, localAngularVelocity)) return false;
        Remember(Vector3.Zero);
        return true;
    }

    /// <summary>Reads the input back and counts a difference from the last write.</summary>
    public Vector3 Check()
    {
        var readBack = ShipAccess.ReadMovement(Grid);
        if (written && (readBack - LastWritten).Length() > 0.0001f && Differences++ < LoggedDifferences)
            FlightLog.Warn($"{tag} input changed by something else: wrote {LastWritten}, now {readBack}");
        return readBack;
    }

    private void Remember(Vector3 movement)
    {
        LastWritten = movement;
        written = true;
    }
}
