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
/// Reads the keyboard device directly, so the stop key does not depend on input focus. Stop key (<see
/// cref="Config.StopKey"/>) stops all miners; Alt+Insert opens the dialog.
/// </summary>
internal static class Hotkeys
{
    private static bool stopDown, insertDown, failed;

    /// <summary>Server and client sessions both update; only the server one polls, so each press counts once.</summary>
    public static void Poll(Session session)
    {
        try
        {
            if (!ServerWorld.TryFind(session, out _, out _)) return;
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
        IInputDevice keyboard = Singleton<InputDeviceManager>.Instance?.Keyboard;
        if (keyboard == null) return;

        bool stop = Config.Current.StopKey.IsDown(keyboard);
        if (stop && !stopDown) FlightControl.RequestEmergencyStop();
        stopDown = stop;

        bool insert = keyboard.GetDigitalState(KeyboardInputs.Insert);
        if (insert && !insertDown && keyboard.GetDigitalState(KeyboardInputs.Alt)) MinerScreen.Open();
        insertDown = insert;
    }
}
