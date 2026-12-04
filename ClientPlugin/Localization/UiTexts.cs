using System;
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

    /// <summary>Set by the plugin to tell whether the game language is Russian; not set (English) in the tests.</summary>
    public static Func<bool> RussianSelected { get; set; }

    /// <summary>Follows the game language: Russian for ru-*, English for all others (Lone 3 Dec).</summary>
    public static UiTexts Current => RussianSelected?.Invoke() == true ? Russian : English;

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
    public abstract string NoMiners { get; }
    /// <summary>An ore marker in the dropdown: distance from the miner in metres and the ore in its box.</summary>
    public abstract string OreRow(string ore, double distance, string amount);
    /// <summary>A predicted ore mass, rounded to two digits and marked as rough.</summary>
    public abstract string OreTonnes(double tonnes);
    /// <summary>In place of the tonnage until the ore is counted.</summary>
    public abstract string OreNotCounted { get; }
    /// <summary>In place of the tonnage of a marker whose ore cannot be read.</summary>
    public abstract string OreUnreadable { get; }
    /// <summary>An ore row of a deposit that another miner works on.</summary>
    public abstract string Battery(string charge);
    public abstract string Hydrogen(string level);
    public abstract string Percent(double percent);
    /// <summary>Cargo now and the safe maximum, in tonnes. <paramref name="max"/> is null when unknown.</summary>
    public abstract string Cargo(double tonnes, double? max);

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
    public abstract string InfoMotherShip { get; }
    /// <summary>A number with a space between thousands.</summary>
    public abstract string Number(double value, int decimals);
    public abstract string TonnesValue(double tonnes, int decimals);
    public abstract string GravityValue(double g);
    public abstract string WorkingOf(int working, int total);
    public abstract string CountOf(string name, int count);
    public abstract string Kilowatts(double kilowatts);
    public abstract string NeedOfSupply(double need, double supply);
    public abstract string Metres(double metres);
    public abstract string AreaValue(double width, double height);

    // What a miner is doing.
    public abstract string Ready { get; }
    /// <summary>A miner outside its base with no saved flight that fits: it waits where it is.</summary>
    public abstract string MinerLost { get; }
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
