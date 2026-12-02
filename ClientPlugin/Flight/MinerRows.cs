using System.Collections.Generic;
using ClientPlugin.Localization;
using ClientPlugin.Probe;

namespace ClientPlugin.Flight;

/// <summary>One dialog row. Immutable: made on the server thread, read by the UI thread.</summary>
internal sealed record MinerRow(
    string Key, string Tag, string Name, string Status, StatusTone Tone, string Battery, string Hydrogen, string Cargo, bool CargoOver,
    IReadOnlyList<OrePoint> Ores, bool CanStart, bool CanDock, bool CanStop, OrePoint Mining, MinerSheet Info,
    DrillSetting Drills);

internal static class MinerRows
{
    public static string Battery(GridInfo grid) => Percent(Ship.Of(grid).Power.Battery());

    public static string Hydrogen(GridInfo grid) => Percent(Ship.Of(grid).Power.Hydrogen());

    public static string Cargo(in CargoLoad load) => UiTexts.Current.Cargo(load.Tonnes, load.MaxTonnes);

    private static string Percent(Charge charge) =>
        charge.Share is { } share ? UiTexts.Current.Percent(100 * share) : UiTexts.NoValue;
}
