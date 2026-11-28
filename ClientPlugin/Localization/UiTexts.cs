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

    /// <summary>English only so far: which other languages to add is not decided.</summary>
    public static UiTexts Current => English;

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
    public abstract string Battery(string charge);
    public abstract string Hydrogen(string level);
    public abstract string Percent(double percent);
    /// <summary>Cargo now and the safe maximum, in tonnes. <paramref name="max"/> is null when unknown.</summary>
    public abstract string Cargo(double tonnes, double? max);

    // What a miner is doing.
    public abstract string Ready { get; }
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
    public abstract string Moving(double along, double length);
    public abstract string Returning(double along, double length);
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
