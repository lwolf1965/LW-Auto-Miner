using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Where and why a flight ended, and the state it was in. The place is null when the ship could not be read.</summary>
internal readonly record struct StopSpot(StopReason Reason, FlightState State, Vector3D? Place);

/// <summary>The text a row shows for a miner until it is docked again or started again.</summary>
internal sealed record LastResult(string Text, StatusTone Tone, bool LeftDock);

/// <summary>
/// Everything the control remembers about one miner that is not flying: the last result, whether it goes home by itself and
/// how often it has tried, whether it waits for its base, and where its last flight stopped. One place instead of seven
/// lists that were cleared by different events (M2, 11 Dec: a pilot left, and the tries from before still counted).
/// A pilot taking or leaving the miner, and docking, clear what was held against it.
/// </summary>
internal sealed class MinerCase
{
    public const int MaxTries = 3;
    /// <summary>Two stops this close with the same reason are the same stop: a try from the same place cannot work.</summary>
    public const double SameSpotMetres = 1;

    private bool notedFitting, notedNotFitting;

    /// <summary>What the row says after a flight; null when nothing is held.</summary>
    public LastResult Result { get; set; }

    /// <summary>The miner goes home by itself at the next chance: left outside by a load, a pilot who left, a flight that failed.</summary>
    public bool GoesHome { get; set; }

    /// <summary>How many times it went home by itself since the last pilot or dock.</summary>
    public int Tries { get; private set; }

    /// <summary>
    /// How many times in a row it went home by itself and then went on mining; reset when a flight ends in the normal way.
    /// A stop that comes again and again ends it: the pilot is called.
    /// </summary>
    public int Continues { get; set; }

    public const int MaxContinues = 3;

    /// <summary>It goes home because a pilot left it: it does not go on mining after the dock.</summary>
    public bool PilotHome { get; set; }

    /// <summary>Its base was not found: it waits where it is.</summary>
    public bool WaitsForBase { get; set; }

    /// <summary>The log already said that the base is back.</summary>
    public bool BaseBackNoted { get; set; }

    /// <summary>Where the last flight stopped for a reason a miner can go home from; null when none, or after a pilot or a dock.</summary>
    public StopSpot? LastStop { get; private set; }

    /// <summary>The same stop happened twice at the same spot: no new try, the pilot is called.</summary>
    public bool WaitsForPilot { get; private set; }

    /// <summary>Counts a try; false when the limit is passed.</summary>
    public bool CountTry()
    {
        Tries++;
        return Tries <= MaxTries;
    }

    /// <summary>
    /// Notes a stop. True when it is the same as the one before (same reason, within <see cref="SameSpotMetres"/>): then
    /// the miner does not try again by itself.
    /// </summary>
    public bool StoppedAgain(StopSpot stop)
    {
        bool same = LastStop is { } last && last.Reason == stop.Reason && last.Place is { } before &&
                    stop.Place is { } now && Vector3D.Distance(before, now) <= SameSpotMetres;
        LastStop = stop;
        WaitsForPilot = same;
        return same;
    }

    /// <summary>The first time per kind: whether to write a "can be resumed" line to the log.</summary>
    public bool NoteSaved(bool fits)
    {
        if (fits)
        {
            bool first = !notedFitting;
            notedFitting = true;
            return first;
        }
        bool firstNot = !notedNotFitting;
        notedNotFitting = true;
        return firstNot;
    }

    /// <summary>A pilot took or left the miner: the pilot sorted it out, so the old result, tries and stops are old.</summary>
    public void PilotChanged()
    {
        Result = null;
        GoesHome = false;
        PilotHome = false;
        Tries = 0;
        BaseBackNoted = false;
        LastStop = null;
        WaitsForPilot = false;
        notedFitting = notedNotFitting = false;
    }

    /// <summary>The miner is docked: it needs no more tries. The result stays until the dialog shows it once.</summary>
    public void Docked()
    {
        GoesHome = false;
        PilotHome = false;
        Tries = 0;
        LastStop = null;
        WaitsForPilot = false;
    }
}

/// <summary>The cases of the miners of this world, by miner key.</summary>
internal sealed class MinerCases
{
    private readonly Dictionary<string, MinerCase> byKey = new();

    public MinerCase Of(string key)
    {
        if (!byKey.TryGetValue(key, out MinerCase found)) byKey[key] = found = new MinerCase();
        return found;
    }

    public MinerCase Find(string key) => byKey.GetValueOrDefault(key);

    /// <summary>A copy: the cases may change while it is walked.</summary>
    public List<KeyValuePair<string, MinerCase>> All() => byKey.ToList();

    public bool AnyGoesHome => byKey.Values.Any(c => c.GoesHome);

    public void Clear() => byKey.Clear();
}
