using System;
using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>
/// The ore amounts of the markers listed in this world, and which of them to count next: new ones first, then those
/// whose count is old, because mining takes ore out of a box that stays. A marker that moved or whose box changed is a
/// new one. Pure; times are in seconds.
/// </summary>
internal sealed class OreCountQueue
{
    /// <summary>
    /// How far the middle and each box side may differ, in metres, and still be the same marker. Small on purpose: two
    /// small deposits can lie a few metres apart.
    /// </summary>
    public const double SamePlace = 1, SameSize = 1;

    public const double RecountSeconds = 60;

    private sealed class Entry
    {
        public string Tag;
        public OreTarget Target;
        public OreAmount Amount;
        public double CountedAt;
        public bool Queued;
    }

    private readonly List<Entry> entries = new();
    private readonly Queue<Entry> fresh = new(), old = new();

    public int Waiting => fresh.Count + old.Count;

    /// <summary>A marker as a dialog row lists it now. Returns what is known about it.</summary>
    /// <param name="tag">The miner whose row it is.</param>
    public OreAmount Offer(string tag, OreTarget target, double now)
    {
        Entry entry = Find(target);
        if (entry == null)
        {
            entry = new Entry { Tag = tag, Target = target, Queued = true };
            entries.Add(entry);
            fresh.Enqueue(entry);
        }
        else
        {
            entry.Tag = tag;
            if (!entry.Queued && now - entry.CountedAt >= RecountSeconds)
            {
                entry.Queued = true;
                old.Enqueue(entry);
            }
        }
        return entry.Amount;
    }

    /// <summary>What an earlier count says about a marker, without queueing it. Not counted: the default.</summary>
    public OreAmount Known(in OreTarget target) => Find(target)?.Amount ?? default;

    /// <summary>The next marker to count. It must be answered with <see cref="Done"/> or <see cref="Forget"/>.</summary>
    public bool TryTake(out string tag, out OreTarget target)
    {
        bool taken = fresh.TryDequeue(out Entry next) || old.TryDequeue(out next);
        tag = next?.Tag;
        target = next?.Target ?? default;
        return taken;
    }

    public void Done(in OreTarget target, OreAmount amount, double now)
    {
        if (Find(target) is not { } entry) return;
        entry.Amount = amount;
        entry.CountedAt = now;
        entry.Queued = false;
    }

    /// <summary>It could not be tried: the next offer makes it a new marker.</summary>
    public void Forget(in OreTarget target)
    {
        if (Find(target) is { } entry) entries.Remove(entry);
    }

    public void Clear()
    {
        entries.Clear();
        fresh.Clear();
        old.Clear();
    }

    private Entry Find(in OreTarget target)
    {
        foreach (Entry entry in entries)
        {
            if (Same(entry.Target, target)) return entry;
        }
        return null;
    }

    private static bool Same(in OreTarget a, in OreTarget b) =>
        a.Ore == b.Ore && (a.Position - b.Position).Length() <= SamePlace &&
        Math.Abs(a.BoxSize.X - b.BoxSize.X) <= SameSize && Math.Abs(a.BoxSize.Y - b.BoxSize.Y) <= SameSize &&
        Math.Abs(a.BoxSize.Z - b.BoxSize.Z) <= SameSize;
}
