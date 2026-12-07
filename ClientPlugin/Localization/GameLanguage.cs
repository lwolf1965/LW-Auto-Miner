using System;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;

namespace ClientPlugin.Localization;

/// <summary>The language the game is set to. Read when the texts are asked for, so a change shows at once.</summary>
internal static class GameLanguage
{
    /// <summary>The game's culture name such as "de-DE", or null when it cannot be read.</summary>
    public static string CultureName()
    {
        try
        {
            return Singleton<LocalizationManager>.Instance.CurrentCulture.String;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
