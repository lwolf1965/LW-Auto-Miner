using System;
using System.Collections.Generic;
using System.Globalization;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// Every word the player sees, one subclass per language, so the compiler refuses a language with a missing text. Texts
/// with values are methods, for each language's word order; whole sentences, never glued. Names of ores, grids and
/// blocks come from the game and the player.
/// </summary>
internal abstract class UiTexts
{
    /// <summary>Shown where there is no value. The same in every language.</summary>
    public const string NoValue = "–";

    /// <summary>The plugin's name, never translated.</summary>
    public const string PluginTitle = "LW Auto Miner";

    public static readonly UiTexts English = new EnglishTexts();
    public static readonly UiTexts Russian = new RussianTexts();
    public static readonly UiTexts Czech = new CzechTexts();
    public static readonly UiTexts German = new GermanTexts();
    public static readonly UiTexts Spanish = new SpanishTexts();
    public static readonly UiTexts French = new FrenchTexts();
    public static readonly UiTexts Italian = new ItalianTexts();
    public static readonly UiTexts Japanese = new JapaneseTexts();
    public static readonly UiTexts Korean = new KoreanTexts();
    public static readonly UiTexts Polish = new PolishTexts();
    public static readonly UiTexts PortugueseBrazil = new PortugueseBrazilTexts();
    public static readonly UiTexts Turkish = new TurkishTexts();
    public static readonly UiTexts ChineseSimplified = new ChineseSimplifiedTexts();
    public static readonly UiTexts ChineseTraditional = new ChineseTraditionalTexts();

    /// <summary>Every language, English first. The tests walk this list.</summary>
    public static readonly IReadOnlyList<UiTexts> All = new[]
    {
        English, Russian, Czech, German, Spanish, French, Italian, Japanese, Korean, Polish, PortugueseBrazil, Turkish,
        ChineseSimplified, ChineseTraditional,
    };

    /// <summary>Set by the plugin to read the game language (a culture name such as "de-DE"); not set (English) in the tests.</summary>
    public static Func<string> CultureName { get; set; }

    /// <summary>Follows the game language, English for every language not translated.</summary>
    public static UiTexts Current => For(CultureName?.Invoke());

    /// <summary>The texts for a culture name such as "pt-BR", "zh-Hant-TW" or "de"; English when it is not known.</summary>
    public static UiTexts For(string culture)
    {
        if (string.IsNullOrWhiteSpace(culture)) return English;
        string name = culture.Trim().Replace('_', '-');
        int dash = name.IndexOf('-');
        string language = (dash < 0 ? name : name.Substring(0, dash)).ToLowerInvariant();
        return language switch
        {
            "ru" => Russian,
            "cs" => Czech,
            "de" => German,
            "es" => Spanish,
            "fr" => French,
            "it" => Italian,
            "ja" => Japanese,
            "ko" => Korean,
            "pl" => Polish,
            "pt" => PortugueseBrazil,
            "tr" => Turkish,
            "zh" => IsTraditionalChinese(name) ? ChineseTraditional : ChineseSimplified,
            _ => English,
        };
    }

    private static bool IsTraditionalChinese(string name) =>
        name.Contains("Hant", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase);

    /// <summary>The culture the texts are written for, as the game names its language folders.</summary>
    public abstract string Code { get; }

    /// <summary>How numbers are written in this language: the decimal mark and the thousands separator.</summary>
    protected abstract NumberStyle Numbers { get; }

    // Units. Latin symbols unless a language overrides them.
    protected virtual string TonneUnit => "t";
    protected virtual string KilotonneUnit => "kt";
    protected virtual string MegatonneUnit => "Mt";
    protected virtual string KilowattUnit => "kW";
    protected virtual string MetreUnit => "m";
    protected virtual string GravityUnit => "g";

    /// <summary>A whole number, the same in every culture.</summary>
    protected static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    // The settings dialog.
    public abstract string SettingsTitle { get; }
    public abstract string SettingsMinCells { get; }
    public abstract string SettingsSpacing { get; }
    public abstract string SettingsStopKey { get; }

    // The dialog. MinerScreen's columns and buttons grow with longer words.
    public abstract string MinerColumn { get; }
    public abstract string ResourcesColumn { get; }
    public abstract string CargoColumn { get; }
    public abstract string OreColumn { get; }
    public abstract string StartButton { get; }
    public abstract string DockButton { get; }
    public abstract string StopButton { get; }
    public abstract string DockAllButton { get; }
    public abstract string StopAllButton { get; }
    public abstract string CloseButton { get; }
    // The miner's own dialog (click on its name): drills and line spacing are settings of the miner.
    public abstract string MinerSetupTitle { get; }
    /// <summary>The check box: the miner follows the plugin's line spacing, shown as <paramref name="percent"/>.</summary>
    public abstract string SetupUsePlugin(int percent);
    public abstract string ApplyButton { get; }
    public abstract string CancelButton { get; }
    /// <summary>Shown while the miner flies: its settings cannot be changed now.</summary>
    public abstract string SetupLocked { get; }
    public abstract string NoMiners { get; }
    /// <summary>An ore marker in the dropdown: distance from the miner in metres and the ore in its box.</summary>
    public string OreRow(string ore, double distance, string amount) => $"{ore} · {Whole(distance)} {MetreUnit} · {amount}";
    /// <summary>
    /// A predicted ore mass, rounded to two digits and marked as rough. Thousands of tonnes as kt and millions as Mt, so
    /// a big deposit stays short.
    /// </summary>
    public string OreTonnes(double tonnes) => tonnes >= 1_000_000
        ? $"~{Numbers.TwoDigits(tonnes / 1_000_000)} {MegatonneUnit}"
        : tonnes >= 1000 ? $"~{Numbers.TwoDigits(tonnes / 1000)} {KilotonneUnit}" : $"~{Numbers.TwoDigits(tonnes)} {TonneUnit}";
    /// <summary>In place of the tonnage until the ore is counted.</summary>
    public string OreNotCounted => "… " + TonneUnit;
    /// <summary>In place of the tonnage of a marker whose ore cannot be read.</summary>
    public abstract string OreUnreadable { get; }
    /// <summary>An ore row of a deposit that another miner works on.</summary>
    public abstract string Battery(string charge);
    public abstract string Hydrogen(string level);
    public virtual string Percent(double percent) => Whole(percent) + "%";
    /// <summary>Cargo now and the safe maximum, in tonnes. <paramref name="max"/> is null when unknown.</summary>
    public string Cargo(double tonnes, double? max) =>
        $"{Whole(tonnes)} / {(max.HasValue ? Whole(max.Value) : NoValue)} {TonneUnit}";

    // The tooltip on a miner's name, see MinerSheet. InfoWeakest marks the smallest thrust.
    public abstract string InfoProblems { get; }
    public abstract string InfoNoAntenna { get; }
    public abstract string InfoNoOreDetector { get; }
    public abstract string InfoDrillDirectionUnclear { get; }
    /// <summary>A line of the drill setting dropdown on a miner's card.</summary>
    public abstract string DrillsChoice(DrillSetting setting);
    public abstract string InfoNoThrust(string directions);
    /// <summary>A direction as seen along the drills.</summary>
    public abstract string Direction(ShipDirection direction);
    public abstract string InfoMassSection { get; }
    public abstract string InfoShipMass { get; }
    public abstract string InfoFullMass { get; }
    public abstract string InfoCargoLimit { get; }
    public abstract string InfoStorage { get; }
    public abstract string InfoThrustSection { get; }
    public abstract string InfoKilonewtons { get; }
    public abstract string InfoSpace { get; }
    public abstract string InfoSpaceNote { get; }
    public abstract string InfoGravityNote(string gravity);
    public abstract string InfoWeakest { get; }
    public abstract string InfoEnginesSection { get; }
    public abstract string InfoThrusters(ThrusterKind kind);
    public abstract string InfoGyroscopes { get; }
    public abstract string InfoBattery { get; }
    public abstract string InfoHydrogen { get; }
    public abstract string InfoOtherPower { get; }
    public abstract string InfoNone { get; }
    public abstract string InfoPowerDraw { get; }
    public abstract string InfoFlightPower { get; }
    public abstract string InfoMiningSection { get; }
    public abstract string InfoDrills { get; }
    public abstract string InfoDrillArea { get; }
    public abstract string InfoOreDetector { get; }
    public abstract string InfoLinkSection { get; }
    public abstract string InfoAntenna { get; }
    public abstract string InfoPresent { get; }
    public abstract string InfoNotFound { get; }
    public abstract string InfoRegistrationGrid { get; }
    /// <summary>A number with the thousands separator and decimal mark of the language.</summary>
    public string Number(double value, int decimals) => Numbers.Group(value, decimals);
    public string TonnesValue(double tonnes, int decimals) => Number(tonnes, decimals) + " " + TonneUnit;
    public string GravityValue(double g) => Numbers.Fixed(g, "0.00") + " " + GravityUnit;
    public string WorkingOf(int working, int total) => $"{working} / {total}";
    public string CountOf(string name, int count) => $"{name} × {count}";
    public string Kilowatts(double kilowatts) => Number(kilowatts, 0) + " " + KilowattUnit;
    /// <summary>The power a flight needs, then what the ship supplies.</summary>
    public abstract string NeedOfSupply(double need, double supply);
    public string Metres(double metres) => Number(metres, 0) + " " + MetreUnit;
    public string AreaValue(double width, double height) =>
        Numbers.Fixed(width, "0.0") + " × " + Numbers.Fixed(height, "0.0") + " " + MetreUnit;

    // What a miner is doing.
    public abstract string Ready { get; }
    /// <summary>A miner outside its base with no saved flight that fits: it waits where it is.</summary>
    public abstract string MinerLost { get; }
    /// <summary>A miner outside the dock that has no flight: Dock brings it home from where it is.</summary>
    public abstract string WaitsForPilot { get; }
    public abstract string PilotInControl { get; }
    public abstract string UnloadWaiting { get; }
    public abstract string Undocking { get; }
    public abstract string Turning { get; }
    public abstract string Braking { get; }
    public abstract string Docking { get; }
    public abstract string UnloadWaitingBecause(string why);
    public abstract string Done { get; }
    public abstract string DoneBecause(string why);
    public abstract string Describe(DoneReason reason);
    public abstract string FindWayHome { get; }
    public abstract string FindWayHomeNoSignal { get; }
    public abstract string FindWayHomeMotherMoving { get; }
    public abstract string FindWayHomeBlocked { get; }
    public abstract string Moving(double along, double length);
    public abstract string Returning(double along, double length);
    /// <summary>The miner stands until another one is out of its way.</summary>
    public abstract string WaitingFor(string minerName);
    /// <summary>Why both stopped: each waited for the other.</summary>
    public abstract string WaitingForOneThatWaits(string minerName);
    public abstract string Drilling(double depth, double length);
    public abstract string BackingOut(double depth, double length);
    public abstract string Stuck(bool inOre, double depth, double length);

    // Why a miner did not start, or why a flight stopped.
    public abstract string NotReady(string why);
    public abstract string Stopped(string why);
    public abstract string ObstacleNamed(string name);
    public abstract string UnknownObject { get; }
    public abstract string TerrainOrObject { get; }
    public abstract string Describe(StartRefusal refusal);
    public abstract string Describe(StopReason reason, string emergencyKey);
}
