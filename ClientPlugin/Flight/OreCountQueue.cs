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

    /// <summary>A marker whose data was not there (far or not loaded yet) is tried again sooner.</summary>
    public const double RetrySeconds = 10;

    private sealed class Entry
    {
        public string Tag;
        public OreTarget Target;
        public OreAmount Amount;
        public double CountedAt;
        public bool Queued;
        /// <summary>A flight found nothing at the marker: it stays empty until the world is loaded again.</summary>
        public bool Pinned;
    }

    private readonly List<Entry> entries = new();
    private readonly List<Entry> fresh = new(), old = new();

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
            fresh.Add(entry);
        }
        else
        {
            entry.Tag = tag;
            if (!entry.Queued && !entry.Pinned &&
                now - entry.CountedAt >= (entry.Amount.State == OreAmountState.Unread ? RetrySeconds : RecountSeconds))
            {
                entry.Queued = true;
                old.Add(entry);
            }
        }
        return entry.Amount;
    }

    /// <summary>What an earlier count says about a marker, without queueing it. Not counted: the default.</summary>
    public OreAmount Known(in OreTarget target) => Find(target)?.Amount ?? default;

    /// <summary>The next marker to count. It must be answered with <see cref="Done"/> or <see cref="Forget"/>.</summary>
    public bool TryTake(out string tag, out OreTarget target)
    {
        bool taken = TakeSmallest(fresh, out Entry next) || TakeSmallest(old, out next);
        tag = next?.Tag;
        target = next?.Target ?? default;
        return taken;
    }

    /// <summary>The smallest box first: its count is quick, so the dialog fills fast and a huge one comes last.</summary>
    private static bool TakeSmallest(List<Entry> list, out Entry smallest)
    {
        smallest = null;
        double least = double.MaxValue;
        foreach (Entry entry in list)
        {
            double volume = (double)entry.Target.BoxSize.X * entry.Target.BoxSize.Y * entry.Target.BoxSize.Z;
            if (volume >= least) continue;
            least = volume;
            smallest = entry;
        }
        return smallest != null && list.Remove(smallest);
    }

    /// <summary>
    /// A flight found no rock at the marker (empty space or no rock on the way): it is listed as empty and not counted
    /// again, so no other trip goes there.
    /// </summary>
    public void MarkEmpty(string tag, in OreTarget target, double now)
    {
        Entry entry = Find(target);
        if (entry == null)
        {
            entry = new Entry { Tag = tag, Target = target };
            entries.Add(entry);
        }
        entry.Amount = new OreAmount(OreAmountState.Empty);
        entry.CountedAt = now;
        entry.Queued = false;
        entry.Pinned = true;
    }

    public void Done(in OreTarget target, OreAmount amount, double now)
    {
        if (Find(target) is not { } entry || entry.Pinned) return;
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
