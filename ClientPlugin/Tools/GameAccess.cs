using System;
using HarmonyLib;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;

namespace ClientPlugin.Tools;

/// <summary>
/// Reaches the game's SharedUIComponent (same code as LW Cargo Manager).
/// Keen.Game2.GameAppComponent is internal and GetSharedUI() is private, so both need reflection.
/// </summary>
internal static class GameAccess
{
    public static SharedUIComponent GetSharedUI()
    {
        var engine = Singleton<VRageCore>.Instance?.Engine;
        if (engine == null) return null;

        var gameAppType = AccessTools.TypeByName("Keen.Game2.GameAppComponent");
        if (gameAppType == null) return null;

        // Entity has a generic and a non-generic Get, so filter by the generic one.
        var get = AccessTools.FirstMethod(engine.GetType(),
            m => m.Name == "Get" && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);
        var gameApp = get?.MakeGenericMethod(gameAppType).Invoke(engine, new object[] { default(StringId) });
        if (gameApp == null) return null;

        return AccessTools.Method(gameAppType, "GetSharedUI")?.Invoke(gameApp, null) as SharedUIComponent;
    }
}
