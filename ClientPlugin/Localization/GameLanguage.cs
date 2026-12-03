using System;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;

namespace ClientPlugin.Localization;

/// <summary>The language the game is set to. Read when the texts are asked for, so a change shows at once.</summary>
internal static class GameLanguage
{
    public static bool IsRussian()
    {
        try
        {
            string culture = Singleton<LocalizationManager>.Instance.CurrentCulture.String;
            return culture != null && culture.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
