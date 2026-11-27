namespace ClientPlugin.Flight;

/// <summary>Which items must be unloaded before the next trip: ore and stone.</summary>
internal static class MinedRules
{
    /// <summary>
    /// The game's ore flag, or the definition path. No stone item seen yet; the log lists every item left, so a missed
    /// kind shows.
    /// </summary>
    public static bool IsMined(bool oreFlag, string definition) =>
        oreFlag || definition != null &&
        (definition.Contains("\\Ores\\", System.StringComparison.OrdinalIgnoreCase) ||
         definition.Contains("IceOre", System.StringComparison.OrdinalIgnoreCase) ||
         definition.Contains("Stone", System.StringComparison.OrdinalIgnoreCase));
}
