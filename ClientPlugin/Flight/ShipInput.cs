using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Remembers what was written, to see whether something else changes it.</summary>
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

    public bool WriteTurn(Vector3 localAngularVelocity) => WriteMoveAndTurn(Vector3.Zero, localAngularVelocity);

    public bool WriteMoveAndTurn(Vector3 movement, Vector3 localAngularVelocity)
    {
        if (!ShipAccess.WriteMoveAndTurn(Grid, movement, localAngularVelocity)) return false;
        Remember(movement);
        return true;
    }

    public Vector3 Check()
    {
        Vector3 readBack = ShipAccess.ReadMovement(Grid);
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
