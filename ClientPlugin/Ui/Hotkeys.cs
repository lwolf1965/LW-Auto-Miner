using System;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Input;
using Keen.VRage.Input;
using Keen.VRage.Library.Utils;

namespace ClientPlugin.Ui;

/// <summary>
/// Reads the keyboard device directly, so the stop key does not depend on which screen has the input focus.
/// Stop key (see <see cref="KeySettings"/>) = stop all miners. Alt+Insert = open the dialog. Polled once per server update.
/// </summary>
internal static class Hotkeys
{
    private static bool stopDown, insertDown, failed;

    /// <summary>Server and client sessions both update; only the server one polls, so each press counts once.</summary>
    public static void Poll(Session session)
    {
        try
        {
            var scene = ProbeEngine.Host?.Scene?.UserObject as GameCoreScene;
            var world = scene?.GameServer?.TryGet<WorldSessionComponent>();
            if (world == null || !ReferenceEquals(world.OwnedSession, session)) return;
            Read();
        }
        catch (Exception e)
        {
            if (!failed) FlightLog.Error("Hotkeys failed: " + e);
            failed = true;
        }
    }

    private static void Read()
    {
        var keyboard = Singleton<InputDeviceManager>.Instance?.Keyboard;
        if (keyboard == null) return;

        var stop = keyboard.GetDigitalState(KeySettings.EmergencyStop);
        if (stop && !stopDown) FlightControl.RequestEmergencyStop();
        stopDown = stop;

        var insert = keyboard.GetDigitalState(KeyboardInputs.Insert);
        if (insert && !insertDown && keyboard.GetDigitalState(KeyboardInputs.Alt)) MinerScreen.Open();
        insertDown = insert;
    }
}
