// From CometWorks/client2-plugin-template (MIT, (c) 2026 Viktor Ferenczi). LW Auto Miner: typed.
using System;
using Keen.VRage.UI.Screens;

namespace ClientPlugin.Settings;

internal sealed class SettingsScreenViewModel : ScreenViewModel
{
    private readonly Action closed;

    public SettingsScreenViewModel(Action closed)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;
        this.closed = closed;
        InitializeInputContext();
    }

    public override void OnClose()
    {
        base.OnClose();
        closed?.Invoke();
    }
}
