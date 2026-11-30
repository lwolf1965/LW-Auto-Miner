using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Probe;

/// <summary>
/// Subscribes to the ore detectors of the miners and the mother ship as an Event Controller does, so they scan with
/// nobody on board. The flight depends on this.
/// </summary>
internal sealed class OreProbe
{
    private const int LoggedPerDetector = 20;

    internal sealed class Watch
    {
        public string Owner;
        public int Added, Removed;
        public readonly Dictionary<OreDetectionId, VoxelMaterialDeposit> Deposits = new();
    }

    private readonly ConditionalWeakTable<OreDetectorComponent, Watch> watches = new();

    public void Attach(ShipScan scan)
    {
        foreach (GridInfo grid in scan.Miners.Concat(scan.Mothers.Select(m => m.Grid)))
        foreach (BlockInfo block in grid.Blocks)
        {
            OreDetectorBlockServerComponent server = block.Entity.TryGet<OreDetectorBlockServerComponent>();
            if (server?.Detector == null) continue;
            ProbeLog.Try("ore subscribe", () => Subscribe(server.Detector, $"{grid.Name} / {block.Name}"));
        }
    }

    public Watch Find(OreDetectorComponent detector) => watches.TryGetValue(detector, out Watch watch) ? watch : null;

    private void Subscribe(OreDetectorComponent detector, string owner)
    {
        if (watches.TryGetValue(detector, out _)) return;
        Watch watch = new() { Owner = owner };
        watches.Add(detector, watch);
        Entity entity = detector.Entity; // the detection signals are raised on the detector's own entity

        OreDetectorComponent.OreDetectionAddedSignal.Subscribe(entity, (_, id, deposit) =>
        {
            watch.Deposits[id] = deposit;
            if (++watch.Added <= LoggedPerDetector)
                ProbeLog.Info($"ORE + {watch.Owner}: {ShipReport.Describe(deposit)}");
        });
        OreDetectorComponent.OreDetectionRemovedSignal.Subscribe(entity, (_, id, _) =>
        {
            watch.Deposits.Remove(id);
            watch.Removed++;
        });
        detector.AddSubscriber();
        ProbeLog.Info($"ORE subscribed: {owner} (subscribers now {detector.SubscriberCount})");
    }
}
