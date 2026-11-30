using ClientPlugin.Settings;

namespace ClientPlugin;

/// <summary>
/// The stop-all key's default, and the name of the key that is set, for status texts. The key itself is in the plugin
/// settings (<see cref="Config.StopKey"/>). Pure.
/// </summary>
internal static class KeySettings
{
    /// <summary>F3: F11 also opened a game debug screen.</summary>
    public const int DefaultStopVk = 0x72;

    public static string EmergencyStopName { get; set; } = KeyNames.Describe(DefaultStopVk, false, false, false);
}
