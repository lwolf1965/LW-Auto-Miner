using System.Collections.Generic;
using ClientPlugin.Flight;
using ClientPlugin.Settings;

namespace ClientPlugin;

/// <summary>
/// The plugin settings, the same for all miners: shown by Pulsar's settings button and saved to Config.xml in the
/// plugin's data folder. Every value is kept in range.
/// </summary>
public sealed class Config
{
    private int minLineCells = LineSettings.DefaultMinCells;
    private int lineSpacingPercent = LineSettings.DefaultSpacing;
    private Binding stopKey = new(KeySettings.DefaultStopVk);

    public static Config Current { get; internal set; } = new();

    /// <summary>
    /// The grid names of the miners whose drills are set to "down" in the miner dialog; all others are "front". Public
    /// for the XML file only.
    /// </summary>
    public List<string> DrillsDownMiners { get; set; } = new();

    // Since 0.1.2.0 the drills side is a setting of the miner (LwAutoMiner-miner-settings.json); the list above is only
    // read once, to bring older choices over.
    internal DrillSetting DrillsOf(string minerName) => MinerSettings.Of(minerName).Drills;

    internal void SetDrills(string minerName, DrillSetting setting) =>
        MinerSettings.Set(minerName, MinerSettings.Of(minerName) with { Drills = setting });

    public int MinLineCells
    {
        get => minLineCells;
        set => minLineCells = LineSettings.CellsInRange(value);
    }

    public int LineSpacingPercent
    {
        get => lineSpacingPercent;
        set => lineSpacingPercent = LineSettings.SpacingInRange(value);
    }

    /// <summary>
    /// Switches on the study tools of the developer: the ship report, the mother ship log, the recorder of manual mining, the
    /// yield probe and the collect logs. They scan the whole world and write big files, so they are off for players. Read
    /// when the game starts; edit Config.xml to change it.
    /// </summary>
    public bool Diagnostics { get; set; }

    /// <summary>Stops all miners. There is always one: clearing it brings back the default.</summary>
    public Binding StopKey
    {
        get => stopKey;
        set => stopKey = value.IsBound ? value : new Binding(KeySettings.DefaultStopVk);
    }

    /// <summary>Hands the values over. A running flight keeps its line settings; the key works at once.</summary>
    internal void Apply()
    {
        LineSettings.Current = new LineSettings(minLineCells, lineSpacingPercent);
        KeySettings.EmergencyStopName = stopKey.Name;
    }

    internal string Describe() =>
        $"minimum {minLineCells} ore cells (lines and list), line spacing {lineSpacingPercent} % of the drill area, " +
        $"stop-all key {stopKey.Name}, diagnostics {(Diagnostics ? "on" : "off")}";
}
