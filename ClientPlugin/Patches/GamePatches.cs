using System;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using ClientPlugin.Ui;
using HarmonyLib;
using Keen.Game2.Client.Input;
using Keen.Game2.Game.SessionComponents;
using Keen.VRage.Core.Game.Systems;

namespace ClientPlugin.Patches;

/// <summary>Captures an entity whose Scene leads to GameCoreScene (same hook as LW Cargo Manager).</summary>
[HarmonyPatch(typeof(InputGameComponent), "Init", [])]
internal static class InputInitPatch
{
    private static void Postfix(InputGameComponent __instance)
    {
        ProbeEngine.Host = __instance.Entity;
        ProbeLog.Info("Input host captured.");
    }
}

/// <summary>Runs the probe after each Session.Update(bool updateLifetime).</summary>
[HarmonyPatch(typeof(Session), nameof(Session.Update), argumentTypes: [typeof(bool)])]
internal static class SessionUpdatePatch
{
    private static void Postfix(Session __instance, bool __0)
    {
        Hotkeys.Poll(__instance);
        FlightControl.OnUpdate(__instance, __0);
        ProbeEngine.OnUpdate(__instance, __0);
    }
}

/// <summary>
/// The game saves the world (every kind: Save, Save as, autosave, the save when leaving): the miners' settings and homes
/// are written to the world's own file at the same moment, so after "exit without saving" or a crash they match the save
/// the world goes back to. Found by name: a renamed method only disables the file (Harmony logs it at start).
/// </summary>
[HarmonyPatch(typeof(WorldSessionComponent), "SaveSessionStateToContainerAsync")]
internal static class WorldSavePatch
{
    private static void Prefix(WorldSessionComponent __instance) => WorldFiles.WorldSaving(__instance);
}
