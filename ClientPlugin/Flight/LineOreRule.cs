namespace ClientPlugin.Flight;

/// <summary>
/// The line is over when no ore is left that the collect cuts can reach on the rest of it, in a few looks in a row. No
/// asteroid data counts as ore.
/// </summary>
internal sealed class LineOreRule
{
    private double age;
    private int empty;

    /// <summary>True when the next look is due.</summary>
    public bool Due(double dt)
    {
        age += dt;
        if (age < MiningScenario.LineOreInterval) return false;
        age = 0;
        return true;
    }

    /// <summary>Takes one look; true: the line is over.</summary>
    public bool Over(bool known, bool found)
    {
        empty = known && !found ? empty + 1 : 0;
        return empty >= MiningScenario.LineOreLooks;
    }

    public int EmptyLooks => empty;
}
