using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ClientPlugin.Probe;
using ClientPlugin.Record;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// Counts the ore cells of the markers the dialog lists, also far ones, for the tonnage in the ore dropdown. One marker
/// at a time, with pauses, so the game does not stall. Every count is logged (ORECOUNT).
/// </summary>
internal sealed class OreCount
{
    private const double PauseSeconds = 0.5;
    /// <summary>A big box is read in slabs of about this many cells, one slab per pause, so the game does not stall.</summary>
    private const long SliceCells = 50_000;
    private const double SlicePauseSeconds = 0.05;

    private sealed class Job
    {
        public string Tag;
        public OreTarget Target;
        public List<(Vector3D Centre, Vector3D Half)> Slabs;
        public int Next, Cast, RayBodies, WithData, TooBig;
        public long Cells;
        public double Distance, RayMs, ReadMs;
        public readonly SortedDictionary<string, int> Ores = new(StringComparer.Ordinal);
    }

    private Job job;

    private readonly OreCountQueue queue = new();
    /// <summary>Every asteroid body found for any marker of this world.</summary>
    private readonly HashSet<VoxelStorageComponentBase> bodies = new();
    private long next;

    /// <summary>
    /// The markers of a dialog row with their amounts, without those that are not worth a line, grouped by ore and the
    /// best trip first (<see cref="OrePoints.ByEfficiency"/>).
    /// </summary>
    public List<OrePoint> Listed(string key, IEnumerable<OrePoint> points, long now, double? cargoLimitKg) =>
        OrePoints.ByEfficiency(points.Select(p => WithAmount(key, p, now))
            .Where(p => !p.Amount.Hidden(Config.Current.MinLineCells)), cargoLimitKg);

    public OrePoint WithAmount(string key, OrePoint point, long now) =>
        point with { Amount = queue.Offer(key, point.Target, TickTime.Seconds(now)) };

    /// <summary>A flight found no rock at the marker: it is not offered again until the world is loaded again.</summary>
    public void MarkEmpty(string key, OreTarget target, long now) => queue.MarkEmpty(key, target, TickTime.Seconds(now));

    /// <summary>The amount the dialog counts already found for a marker, up to a minute old.</summary>
    public OreAmount Known(OreTarget target) => queue.Known(target);

    /// <summary>Counts one marker at once, for the choice of a next trip. Server update thread only.</summary>
    public OreAmount CountNow(Session session, GridInfo miner, OreTarget target)
    {
        try
        {
            return Count(session, miner, target);
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{miner.MinerTag} ORECOUNT {target.Ore} failed: {e}");
            return new OreAmount(OreAmountState.Unread);
        }
    }

    /// <summary>Nothing is being counted and nothing waits.</summary>
    public bool Idle => job == null && queue.Waiting == 0;

    /// <summary>
    /// Counts the next waiting marker, a slab of it per call, if the pause is over. A big box takes many calls and shows
    /// "… t" meanwhile. Server update thread only.
    /// </summary>
    public void Step(Session session, ShipScan scan, long now)
    {
        if (now < next) return;
        if (job == null)
        {
            if (!queue.TryTake(out string tag, out OreTarget target)) return;
            GridInfo miner = scan.Miners.FirstOrDefault(m => m.Key == tag);
            if (miner == null)
            {
                queue.Forget(target);
                return;
            }
            try
            {
                job = Begin(session, miner, tag, target);
            }
            catch (Exception e)
            {
                FlightLog.Warn($"{miner.MinerTag} ORECOUNT {target.Ore} failed: {e}");
                queue.Done(target, new OreAmount(OreAmountState.Unread), TickTime.Seconds(now));
                next = now + TickTime.Ticks(PauseSeconds);
                return;
            }
        }
        Job current = job;
        try
        {
            ReadSlab(current);
        }
        catch (Exception e)
        {
            FlightLog.Warn($"{current.Tag} ORECOUNT {current.Target.Ore} failed: {e}");
            current.TooBig++;
            current.Next = current.Slabs.Count;
        }
        if (current.Next < current.Slabs.Count)
        {
            next = now + TickTime.Ticks(SlicePauseSeconds);
            return;
        }
        job = null;
        next = now + TickTime.Ticks(PauseSeconds);
        queue.Done(current.Target, Finish(current), TickTime.Seconds(now));
    }

    private Job Begin(Session session, GridInfo miner, string tag, OreTarget target)
    {
        Vector3D from = ShipAccess.BoxCentre(miner.Grid);
        Vector3D half = target.BoxSize * 0.5;
        Stopwatch watch = Stopwatch.StartNew();
        VoxelBodies rays = new(session, miner.Grid);
        Job made = new()
        {
            Tag = miner.MinerTag, Target = target, Distance = (target.Position - from).Length(),
            Cast = CastAt(rays, from, target.Position, half), RayBodies = rays.Found.Count,
        };
        bodies.UnionWith(rays.Found);
        made.RayMs = watch.Elapsed.TotalMilliseconds;
        bodies.RemoveWhere(b => !VoxelAccess.IsOpen(b));
        double volume = target.BoxSize.X * target.BoxSize.Y * target.BoxSize.Z;
        made.Slabs = OreSlabs.Slabs(target.Position, half, (int)Math.Max(1, Math.Ceiling(volume / SliceCells)));
        return made;
    }

    private void ReadSlab(Job current)
    {
        Stopwatch watch = Stopwatch.StartNew();
        (Vector3D centre, Vector3D half) = current.Slabs[current.Next++];
        int withData = 0;
        foreach (VoxelStorageComponentBase body in bodies)
        {
            long read = OreBox.Visit(body, centre, half, OreBox.MaxCells,
                (name, _) => current.Ores[name] = current.Ores.GetValueOrDefault(name) + 1, out bool hasData);
            if (read < 0) current.TooBig++;
            if (!hasData) continue;
            withData++;
            current.Cells += read;
        }
        current.WithData = Math.Max(current.WithData, withData);
        current.ReadMs += watch.Elapsed.TotalMilliseconds;
    }

    private OreAmount Finish(Job done)
    {
        OreTarget target = done.Target;
        int ore = done.Ores.GetValueOrDefault(target.Ore);
        OreAmount amount = OreAmount.Of(target, ore, done.TooBig, done.WithData > 0);
        string others = string.Join(", ", done.Ores.Where(o => o.Key != target.Ore).Select(o => $"{o.Key}:{o.Value}"));
        FlightLog.Info($"{done.Tag} ORECOUNT {target.Ore} at=({target.Position.X:0.0}, {target.Position.Y:0.0}, {target.Position.Z:0.0}) " +
                       $"distance={done.Distance:0.0} mother={target.FromMother} " +
                       $"box=({target.BoxSize.X:0.0}, {target.BoxSize.Y:0.0}, {target.BoxSize.Z:0.0}) " +
                       $"rays={done.Cast} rayBodies={done.RayBodies} knownBodies={bodies.Count} bodiesWithData={done.WithData} " +
                       $"slices={done.Slabs.Count} tooBig={done.TooBig} oreCells={ore} otherOre=[{others}] " +
                       $"cellsRead={done.Cells} (rays {done.RayMs:0.0} ms, read {done.ReadMs:0.0} ms) " +
                       $"result={amount.State} tonnes={amount.Tonnes(target.Ore):0.0} " +
                       $"hidden={amount.Hidden(Config.Current.MinLineCells)} waiting={queue.Waiting}");
        return amount;
    }

    public void Clear()
    {
        queue.Clear();
        bodies.Clear();
        job = null;
        next = 0;
    }

    private OreAmount Count(Session session, GridInfo miner, OreTarget target)
    {
        Vector3D from = ShipAccess.BoxCentre(miner.Grid);
        Vector3D centre = target.Position;
        Vector3D half = target.BoxSize * 0.5;

        Stopwatch watch = Stopwatch.StartNew();
        VoxelBodies rays = new(session, miner.Grid);
        int cast = CastAt(rays, from, centre, half);
        bodies.UnionWith(rays.Found);
        double rayMs = watch.Elapsed.TotalMilliseconds;

        watch.Restart();
        bodies.RemoveWhere(b => !VoxelAccess.IsOpen(b));
        SortedDictionary<string, int> ores = new(StringComparer.Ordinal);
        long cells = 0L;
        int withData = 0, tooBig = 0;
        foreach (VoxelStorageComponentBase body in bodies)
        {
            long read = OreBox.Visit(body, centre, half, OreBox.MaxCells - cells,
                (name, _) => ores[name] = ores.GetValueOrDefault(name) + 1, out bool hasData);
            if (read < 0) tooBig++;
            if (!hasData) continue;
            withData++;
            cells += read;
        }

        OreAmount amount = OreAmount.Of(target, ores.GetValueOrDefault(target.Ore), tooBig, withData > 0);
        string others = string.Join(", ", ores.Where(o => o.Key != target.Ore).Select(o => $"{o.Key}:{o.Value}"));
        FlightLog.Info($"{miner.MinerTag} ORECOUNT {target.Ore} at=({centre.X:0.0}, {centre.Y:0.0}, {centre.Z:0.0}) " +
                       $"distance={(centre - from).Length():0.0} mother={target.FromMother} " +
                       $"box=({target.BoxSize.X:0.0}, {target.BoxSize.Y:0.0}, {target.BoxSize.Z:0.0}) " +
                       $"rays={cast} rayBodies={rays.Found.Count} knownBodies={bodies.Count} bodiesWithData={withData} " +
                       $"tooBig={tooBig} oreCells={ores.GetValueOrDefault(target.Ore)} otherOre=[{others}] " +
                       $"cellsRead={cells} (rays {rayMs:0.0} ms, read {watch.Elapsed.TotalMilliseconds:0.0} ms) " +
                       $"result={amount.State} tonnes={amount.Tonnes(target.Ore):0.0} " +
                       $"hidden={amount.Hidden(Config.Current.MinLineCells)} waiting={queue.Waiting}");
        return amount;
    }

    /// <summary>
    /// From the miner to the box centre, corners and side centres, and through the box along its diagonals both ways:
    /// a marker can lie across more than one body. Returns the number of rays.
    /// </summary>
    private static int CastAt(VoxelBodies rays, Vector3D from, Vector3D centre, Vector3D half)
    {
        int cast = 0;
        void Ray(Vector3D start, Vector3D end)
        {
            rays.Cast(start, end);
            cast++;
        }

        Ray(from, centre);
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3D place = OreBox.Corner(centre, half, corner);
            Ray(from, place);
            Ray(place, OreBox.Corner(centre, half, 7 - corner));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Ray(from, centre + new Vector3D(side * half.X, 0, 0));
            Ray(from, centre + new Vector3D(0, side * half.Y, 0));
            Ray(from, centre + new Vector3D(0, 0, side * half.Z));
        }
        return cast;
    }
}
