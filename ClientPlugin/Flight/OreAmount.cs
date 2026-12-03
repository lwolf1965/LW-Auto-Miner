using System.Collections.Generic;

namespace ClientPlugin.Flight;

internal enum OreAmountState
{
    /// <summary>Not counted yet.</summary>
    Waiting,
    /// <summary>The count failed, was not complete or found nothing in a box that has a size.</summary>
    Unread,
    /// <summary>A marker with a box of no size.</summary>
    Empty,
    Counted,
}

/// <summary>
/// How much ore a marker's box holds: ore cells (1 m) counted in the asteroid data, and the tonnage they stand for.
/// Pure.
/// </summary>
internal readonly record struct OreAmount(OreAmountState State, int Cells = 0)
{
    /// <summary>Every ore not measured yet.</summary>
    private const double DefaultKgPerCell = 188;

    /// <summary>
    /// Cargo gained per ore cell mined, in kg, from the trips of 29 and 30 Nov and 3 Dec (nickel 2114 cells, 77.1 t). Rough: it depends on how slowly the
    /// drill cuts. Ores not listed use <see cref="DefaultKgPerCell"/>.
    /// </summary>
    private static readonly Dictionary<string, double> KgPerCell = new()
    {
        ["IronOre"] = 357, ["Silicon"] = 194, ["NickelOre"] = 37, ["MagnesiumOre"] = 39, ["GoldOre"] = 176,
    };

    /// <summary>What a finished count says.</summary>
    /// <param name="tooBig">Asteroid bodies left out because reading them would stall the game.</param>
    public static OreAmount Of(in OreTarget target, int cells, int tooBig)
    {
        if (target.BoxSize.X <= 0 && target.BoxSize.Y <= 0 && target.BoxSize.Z <= 0) return new(OreAmountState.Empty);
        return tooBig > 0 || cells == 0 ? new(OreAmountState.Unread) : new(OreAmountState.Counted, cells);
    }

    /// <summary>A rough figure: all ore in the box, not what a miner can collect.</summary>
    public double Tonnes(string ore) => Cells * KgPerCell.GetValueOrDefault(ore, DefaultKgPerCell) / 1000;

    /// <summary>Not worth a line in the dropdown. A marker whose amount is not known is never hidden.</summary>
    public bool Hidden(int minimumCells) =>
        State == OreAmountState.Empty || State == OreAmountState.Counted && Cells < minimumCells;
}
