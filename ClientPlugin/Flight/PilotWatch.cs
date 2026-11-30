using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>What changed about who is in control of a miner.</summary>
internal enum PilotChange { None, Entered, Left }

/// <summary>
/// Which miners a pilot controls: someone sits in a cockpit and no flight of the plugin is running on the miner. While
/// a flight waits to be unloaded it is still running; any other flight ends when a pilot sits down. Pure logic.
/// </summary>
internal sealed class PilotWatch
{
    private readonly HashSet<string> controlled = new();

    public PilotChange Update(string tag, bool hasPilot, bool flying)
    {
        if (flying)
        {
            controlled.Remove(tag); // the flight shows its own light
            return PilotChange.None;
        }
        if (hasPilot) return controlled.Add(tag) ? PilotChange.Entered : PilotChange.None;
        return controlled.Remove(tag) ? PilotChange.Left : PilotChange.None;
    }

    public void Forget() => controlled.Clear();
}
