using System;
using Keen.VRage.UI.Screens;

namespace ClientPlugin.Ui;

internal sealed class MinerScreenViewModel : ScreenViewModel
{
    /// <summary>Called every UI tick while the screen is open.</summary>
    public Action Refresh { get; set; }
    public Action Closed { get; set; }

    /// <summary>The miner a miner's own dialog is for.</summary>
    public string Key { get; init; }

    public MinerScreenViewModel()
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;
        InitializeInputContext();
        OnTick += () => Refresh?.Invoke();
    }

    public override void OnClose()
    {
        base.OnClose();
        Closed?.Invoke();
    }
}
