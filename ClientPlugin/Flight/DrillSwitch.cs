using System;
using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// Switches the drills with the call of the game's cockpit drill tool. This "soft" activation is not saved with the
/// world, does not take over a drill that is already on, and switching off ends only a soft one. Server only.
/// </summary>
internal enum DrillMode { Collect, Remove }

/// <summary>A mode that is on is ended first. False if there is no drill or one did not take it.</summary>
internal sealed class DrillSwitch
{
    private readonly string tag;
    private readonly List<(string Name, DrillComponent Drill)> drills;
    private DrillMode? mode;

    public DrillSwitch(string tag, GridInfo miner)
    {
        this.tag = tag;
        drills = miner.Blocks
            .Select(b => (b.Name, Drill: b.Entity.TryGet<DrillComponent>()))
            .Where(d => d.Drill != null)
            .ToList();
    }

    /// <summary>
    /// The same mode on every drill; a mode that is on is ended first. False if there is no drill or any drill did not
    /// take it.
    /// </summary>
    public bool TryStart(DrillMode wanted)
    {
        Stop();
        mode = wanted; // set first, so that Stop also covers a failure half way
        foreach ((string name, DrillComponent drill) in drills)
        {
            DrillComponent.ToolAction before = drill.CurrentAction;
            Set(drill, wanted, enabled: true);
            FlightLog.Info($"{tag} DRILL on '{name}' {wanted}: before={before} now={drill.CurrentAction} soft={drill.IsSoftActivated}");
        }
        DrillComponent.ToolAction expected =
            wanted == DrillMode.Collect ? DrillComponent.ToolAction.Primary : DrillComponent.ToolAction.Secondary;
        bool started = drills.Count > 0 && drills.All(d => d.Drill.CurrentAction == expected);
        if (!started) FlightLog.Error($"{tag} DRILL drills did not all start {wanted}: {Describe()}");
        return started;
    }

    private DrillMode? held;

    public void Hold()
    {
        DrillMode? running = mode;
        Stop();
        held = running;
    }

    public bool Release()
    {
        if (held is not { } again) return true;
        held = null;
        return TryStart(again);
    }

    /// <summary>May be called any time. A drill that fails does not keep the others on.</summary>
    public void Stop()
    {
        if (mode is not { } running) return;
        mode = null;
        foreach ((string name, DrillComponent drill) in drills)
        {
            try
            {
                Set(drill, running, enabled: false);
                FlightLog.Info($"{tag} DRILL off '{name}': now={drill.CurrentAction}");
            }
            catch (Exception e)
            {
                FlightLog.Error($"{tag} COULD NOT SWITCH OFF DRILL '{name}': {e}");
            }
        }
    }

    private static void Set(DrillComponent drill, DrillMode wanted, bool enabled)
    {
        if (wanted == DrillMode.Collect) drill.TrySetPrimaryAction(enabled, isSoftActivation: true);
        else drill.TrySetSecondaryAction(enabled, isSoftActivation: true);
    }

    public string Describe() => string.Join(",", drills.Select(d => d.Drill.CurrentAction.ToString()));

    /// <summary>The drill blocks by name with their number, for the log.</summary>
    public string Names => string.Join(", ", drills.GroupBy(d => d.Name).Select(g => $"{g.Key} x{g.Count()}"));
}
