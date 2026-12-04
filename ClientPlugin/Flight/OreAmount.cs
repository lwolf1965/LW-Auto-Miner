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
    private const double DefaultKgPerCell = 65;

    /// <summary>
    /// Cargo gained per ore cell mined, in kg, measured in the VANILLA game (3 Dec 2026, no drill mod): ice 104.5, silicon 65.2,
    /// gold 198.9, lead 719 (all 3.5 m drills), magnesium 66.2 (3.5 m), uranium 73.7 (3.5 m drills x2, 4 Dec: 1,045 cells, 77.0 t), silver 41.9 (5.25 m drills mix, 4 Dec: 4,716 cells, 197.7 t), chromium 37 (5.25 m drills mix, 4 Dec: 313 cells, 11.6 t), iron 94 (5.25 m drills; 3.5 m drills give about a third).
    /// Platinum 72.9 (M1, 3.5 m x2, 451 cells) but 36.0 with drills 5.25 m x4 + 3.5 m x1 (3,555 cells): the figure depends on the drill set, so trips teach <see cref="OreFactors"/> per ore and drill set, never per miner type.
    /// Per voxel the game gives exactly: iron 18, ice 16, lead 16, silicon 9, nickel 9, gold, copper, cobalt and magnesium 8.
    /// Nickel 57.4 (4 Dec: 1,749 cells, 100.4 t, drills 5.25 m x4 + 3.5 m x1, two trips 57.9 and 55.2) is a mix; cobalt 56 is NOT measured: about 7 voxels per cell. Ores not listed use <see cref="DefaultKgPerCell"/>.
    /// </summary>
    private static readonly Dictionary<string, double> KgPerCell = new()
    {
        ["IronOre"] = 94, ["Silicon"] = 65.2, ["NickelOre"] = 57.4, ["CopperOre"] = 35.3, ["TitaniumOre"] = 76.3, ["MagnesiumOre"] = 66.2,
        ["CobaltOre"] = 103.4, ["GoldOre"] = 198.9, ["IceOre"] = 104.5, ["LeadOre"] = 719, ["ChromiumOre"] = 37, ["SilverOre"] = 41.9, ["UraniumOre"] = 73.7, ["PlatinumOre"] = 72.9,
    };

    /// <summary>What a finished count says.</summary>
    /// <param name="tooBig">Asteroid bodies left out because reading them would stall the game.</param>
    /// <param name="dataRead">Some asteroid data was read in the box: no ore cells then means none, not "not loaded".</param>
    public static OreAmount Of(in OreTarget target, int cells, int tooBig, bool dataRead = false)
    {
        if (target.BoxSize.X <= 0 && target.BoxSize.Y <= 0 && target.BoxSize.Z <= 0) return new(OreAmountState.Empty);
        if (tooBig > 0) return new(OreAmountState.Unread);
        return cells == 0 && !dataRead ? new(OreAmountState.Unread) : new(OreAmountState.Counted, cells);
    }

    /// <summary>A rough figure: all ore in the box, not what a miner can collect.</summary>
    public double Tonnes(string ore, string drillSet = null) => Cells * KgPerCellOf(ore, drillSet) / 1000;

    /// <summary>What these drills gained per cell of this ore in earlier trips, else the vanilla table, else the default.</summary>
    public static double KgPerCellOf(string ore, string drillSet) =>
        OreFactors.Per(ore, drillSet) ?? KgPerCell.GetValueOrDefault(ore, DefaultKgPerCell);

    /// <summary>Not worth a line in the dropdown. A marker whose amount is not known is never hidden.</summary>
    public bool Hidden(int minimumCells) =>
        State == OreAmountState.Empty || State == OreAmountState.Counted && Cells < minimumCells;
}
