using System;

namespace ClientPlugin.Flight;

/// <summary>
/// The line settings, the same for all miners. <see cref="Current"/> follows the plugin settings; a flight keeps the
/// values it started with. Pure.
/// </summary>
/// <param name="MinCells">A line with fewer ore cells in reach is not worth drilling.</param>
/// <param name="SpacingPercent">
/// The grid step between lines, in percent of the drilling area: of its height up and down, of its width to the left
/// and right.
/// </param>
internal sealed record LineSettings(int MinCells, int SpacingPercent)
{
    public const int MinCellsLow = 1, MinCellsHigh = 500, DefaultMinCells = 30;
    public const int SpacingLow = 50, SpacingHigh = 90, DefaultSpacing = 90;

    public static readonly LineSettings Default = new(DefaultMinCells, DefaultSpacing);

    public static LineSettings Current { get; set; } = Default;

    public double SpacingShare => SpacingPercent / 100.0;

    public static int CellsInRange(int cells) => Math.Clamp(cells, MinCellsLow, MinCellsHigh);

    public static int SpacingInRange(int percent) => Math.Clamp(percent, SpacingLow, SpacingHigh);
}
