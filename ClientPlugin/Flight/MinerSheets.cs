using System;
using System.Collections.Generic;
using ClientPlugin.Localization;
using ClientPlugin.Probe;

namespace ClientPlugin.Flight;

/// <summary>
/// The tooltip text per miner, read at most once a second: rows are rebuilt on every step during a flight, and this
/// walks all blocks. Server update thread only.
/// </summary>
internal sealed class MinerSheets
{
    private const double Seconds = 1;

    private sealed class Entry
    {
        public long Due;
        public MinerSheet Sheet;
        /// <summary>What was last logged: a new line only when the problems, the gravity or the storage change.</summary>
        public string Logged;
        public bool Failed;
    }

    private readonly Dictionary<string, Entry> entries = new();

    /// <summary>Null when it cannot be read: the name then has no tooltip.</summary>
    public MinerSheet For(ShipScan scan, GridInfo miner, long now)
    {
        string key = miner.Key + miner.Name;
        if (!entries.TryGetValue(key, out Entry entry)) entries[key] = entry = new Entry();
        if (now < entry.Due) return entry.Sheet;
        entry.Due = now + TickTime.Ticks(Seconds);
        try
        {
            MinerFacts facts = MinerFactsReader.Read(scan, miner);
            entry.Sheet = MinerSheet.Of(facts, UiTexts.Current);
            string state = $"{entry.Sheet.Problems}|{entry.Sheet.Thrust?.MaxHeading}|{facts.Storage:0}|{Math.Round(facts.Cargo / 1000)}";
            if (state != entry.Logged)
            {
                entry.Logged = state;
                FlightLog.Info($"{miner.MinerTag} TOOLTIP {MinerFactsReader.Describe(facts, miner)}\n{entry.Sheet.AllText()}");
            }
        }
        catch (Exception e)
        {
            if (!entry.Failed) FlightLog.Warn($"{miner.MinerTag} TOOLTIP cannot be read: {e}");
            entry.Failed = true;
            entry.Sheet = null;
        }
        return entry.Sheet;
    }

    public void Clear() => entries.Clear();
}
