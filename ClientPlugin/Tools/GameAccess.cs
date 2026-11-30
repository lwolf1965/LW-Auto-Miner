using Keen.VRage.DCS.Components;
using System;
using HarmonyLib;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using System.Reflection;
using Keen.VRage.UI.EngineComponents;
using Keen.VRage.UI.Shared.ViewModels;

namespace ClientPlugin.Tools;

/// <summary>
/// Reaches the game's SharedUIComponent. GameAppComponent is internal and GetSharedUI() private, hence reflection.
/// </summary>
internal static class GameAccess
{
    public static SharedUIComponent GetSharedUI()
    {
        Entity engine = Singleton<VRageCore>.Instance?.Engine;
        if (engine == null) return null;

        Type gameAppType = AccessTools.TypeByName("Keen.Game2.GameAppComponent");
        if (gameAppType == null) return null;

        MethodInfo get = GenericGet(engine);
        object gameApp = get?.MakeGenericMethod(gameAppType).Invoke(engine, new object[] { default(StringId) });
        if (gameApp == null) return null;

        return AccessTools.Method(gameAppType, "GetSharedUI")?.Invoke(gameApp, null) as SharedUIComponent;
    }

    /// <summary>The factory that gives a dialog made by a plugin what the game would give it.</summary>
    public static IViewModelFactory GetViewModelFactory()
    {
        Entity engine = Singleton<VRageCore>.Instance?.Engine;
        if (engine == null) return null;

        return GenericGet(engine)?.MakeGenericMethod(typeof(ViewModelFactoryComponent))
            .Invoke(engine, new object[] { default(StringId) }) as IViewModelFactory;
    }

    /// <summary>Entity has a generic and a non-generic Get, so filter by the generic one.</summary>
    private static MethodInfo GenericGet(Entity entity) => AccessTools.FirstMethod(entity.GetType(),
        m => m.Name == "Get" && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);
}
