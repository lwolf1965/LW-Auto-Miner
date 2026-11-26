using Keen.VRage.Core.Input;
using Keen.VRage.Input;

namespace ClientPlugin;

/// <summary>The plugin's hotkeys in one place, so that they can move into settings later.</summary>
internal static class KeySettings
{
    /// <summary>Stops all miners. F3 (Lone): F11 also opened a game debug screen.</summary>
    public static readonly DigitalInput EmergencyStop = KeyboardInputs.F3;

    public const string EmergencyStopName = "F3";
}
