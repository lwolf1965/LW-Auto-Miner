using Keen.VRage.DCS.Accessors;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using Keen.VRage.Voxels.Definitions;

namespace ClientPlugin.Record;

/// <summary>
/// One recording file, read only. DATA: samples, 10 per second. EVENT: changes. SLOW (once a second): mass, cargo,
/// nearest ore boxes. EYE, CHECK, BOX, COST and the map file are experiments.
/// </summary>
internal sealed class MiningRecording : IDisposable
{
    private const double SampleSeconds = 0.1;
    private const double SlowSeconds = 1;

    private readonly StreamWriter writer;
    private readonly Vector3D startPosition;
    private readonly Dictionary<string, string> lastState = new();
    private readonly HashSet<string> knownMaterials = new();
    /// <summary>Drills often share one name, so each gets a number, in the order of the drill report.</summary>
    private readonly Dictionary<Entity, int> drillNumbers = new();
    private double time, nextSample, nextSlow;
    private bool touchedRock;

    // Experiments to find out what can guide the miner to ore. Each is measured and can fail on its own.
    private readonly EyeScan eye = new();
    private readonly VoxelMap map;
    private readonly RecordCheck eyeCheck = new("eye rays"), mapCheck = new("asteroid map"),
        cutCheck = new("cut compare"), depositCheck = new("ore boxes");
    private readonly HashSet<byte> eyeMaterials = new();
    private HashSet<string> deposits = new();

    public MiningRecording(string path, GridInfo miner)
    {
        FilePath = path;
        map = new VoxelMap(Path.ChangeExtension(path, null) + "-map.log");
        writer = new StreamWriter(path, append: false, Encoding.UTF8) { AutoFlush = true };
        WorldTransform pose = ShipAccess.GridTransform(miner.Grid);
        startPosition = ShipAccess.BoxCentre(miner.Grid);

        Line("INFO ", $"{Plugin.Name} {Plugin.Version} manual mining recording of {miner.MinerTag} '{miner.Name}', {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}");
        Line("INFO ", $"start: box centre world={Format.World(startPosition)} orientation={Format.Rotation(pose.Orientation)}");
        Line("INFO ", "nose (where the drills look): " +
                      (DrillNose.TryFind(miner, out _, out string nose) ? "ship-" + nose : "unclear") + ". Axis names are grid axes.");
        Line("INFO ", "t = unpaused seconds; pos = box centre minus start, world axes; rot = ship orientation quaternion; " +
                      "vel, spin, move, turn, wantSpin = grid axes (x right, y up, z backward)");
        foreach ((Entity entity, BlockInfo _, DrillComponent _) in Drills(miner))
            Number(entity);
        foreach (string text in DrillReport.Lines(miner))
            Line("INFO ", text);
        Line("INFO ", FormattableString.Invariant(
            $"EYE lines: {EyeScan.RaysPerStep} of {EyeScan.Rays} rays per sample, from the box centre (pos, rot of the DATA line just before), range {EyeScan.Range} m. ") +
            "Direction i in grid axes: y=1-2(i+0.5)/count, a=i*pi*(3-sqrt5), r=sqrt(1-y*y), (r cos a, y, r sin a). " +
            "'-' nothing, 'distance:material number' rock, G grid, O other");
        Cargo("start", miner);
    }

    public string FilePath { get; }

    public void Tick(double seconds, Session session, ShipScan scan, GridInfo miner, OreProbe ore)
    {
        time += seconds;
        Events(miner);
        if (time < nextSample) return;
        nextSample = Math.Max(nextSample + SampleSeconds, time);
        Sample(miner);
        eyeCheck.Run(() => Line("EYE  ", eye.Step(session, miner, SawMaterial)), Event);
        mapCheck.Run(() => map.Step(time, miner, eye.Storages), Event);
        if (time < nextSlow) return;
        nextSlow = time + SlowSeconds;
        Slow(scan, miner, ore);
        cutCheck.Run(() => CompareCuts(miner), Event);
        depositCheck.Run(() => DepositChanges(scan, miner, ore), Event);
        Line("COST ", string.Join("; ", new[] { eyeCheck, mapCheck, cutCheck, depositCheck }.Select(c => c.TakeCost())));
    }

    private void SawMaterial(byte index)
    {
        if (eyeMaterials.Add(index)) Event($"material number {index} = {VoxelAccess.MaterialName(index)}");
    }

    private void CompareCuts(GridInfo miner)
    {
        foreach ((Entity entity, BlockInfo _, DrillComponent drill) in Drills(miner))
        {
            if (drill.CurrentAction == DrillComponent.ToolAction.None) continue;
            foreach (string text in CutCheck.Lines(drill, eye.Storages))
                Line("CHECK", $"drill #{Number(entity)} {Action(drill.CurrentAction)}: {text}");
        }
    }

    private void DepositChanges(ShipScan scan, GridInfo miner, OreProbe ore)
    {
        HashSet<string> now = OreSources.For(scan, miner, ore)
            .Select(f => $"{OreNames.Short(f.Deposit.Material?.ToString()) ?? "?"} " +
                         $"centreFromStart={Format.World(f.Deposit.Bounds.Center - startPosition)} " +
                         $"size={Format.World(f.Deposit.Bounds.Size)} {(f.FromMother ? "[mother]" : "[miner]")}")
            .ToHashSet();
        foreach (string gone in deposits.Except(now).OrderBy(s => s, StringComparer.Ordinal))
            Line("BOX  ", "gone: " + gone);
        foreach (string added in now.Except(deposits).OrderBy(s => s, StringComparer.Ordinal))
            Line("BOX  ", "new: " + added);
        deposits = now;
    }

    public void End(string reason, GridInfo miner)
    {
        try
        {
            if (miner != null) Cargo("end", miner);
        }
        finally
        {
            Event($"recording ended: {reason}");
            Dispose();
        }
    }

    public void Dispose()
    {
        map.Dispose();
        writer.Dispose();
    }

    private void Events(GridInfo miner)
    {
        WorldTransform pose = ShipAccess.GridTransform(miner.Grid);
        Changed("pilot", ShipAccess.HasPilot(miner) ? "in seat" : "no one in seat");
        Changed("dampeners", miner.Grid.Entity.Data.GetDampenerState().ToString());
        Changed("steering mode (mouse aim)", ShipAccess.SteeringModeActive(miner.Grid) ? "on" : "off");
        Changed("blocks", $"functional blocks={miner.Blocks.Count}, not functional={miner.Blocks.Count(b => !b.Block.Functional)}");

        foreach ((Entity entity, BlockInfo block, DrillComponent drill) in Drills(miner))
        {
            Changed($"drill #{Number(entity)} '{block.Name}'", $"action={Action(drill.CurrentAction)} working={block.Block.Working} touchingVoxels={drill.IsDrillingVoxels}");
            if (!drill.IsDrillingVoxels) continue;

            foreach ((VoxelMaterialDefinition material, int _) in DrillAccess.Detected(drill))
                Material(drill, material);

            if (touchedRock) continue;
            touchedRock = true;
            Event($"FIRST CONTACT (entry): box centre world={Format.World(ShipAccess.BoxCentre(miner.Grid))} " +
                  $"orientation={Format.Rotation(pose.Orientation)}");
        }
    }

    private void Material(DrillComponent drill, VoxelMaterialDefinition material)
    {
        string name = OreNames.Short(material.ToString()) ?? "?";
        if (!knownMaterials.Add(name)) return;
        Event(FormattableString.Invariant($"material {name}: game drill time={DrillAccess.DrillSeconds(drill, material):0.###} s (before the drill's modifier)"));
    }

    private void Sample(GridInfo miner)
    {
        CubeGridComponent grid = miner.Grid;
        DEntityContext data = grid.Entity.Data;
        WorldTransform pose = ShipAccess.GridTransform(grid);
        Quaternion toShip = Quaternion.Inverse(pose.Orientation);
        StringBuilder line = new();
        line.Append("pos=").Append(Format.World(ShipAccess.BoxCentre(grid) - startPosition));
        line.Append(" rot=").Append(Format.Rotation(pose.Orientation));
        line.Append(" vel=").Append(Format.Vec(Vector3.Transform(ShipAccess.Velocity(grid), toShip)));
        line.Append(" spin=").Append(Format.Vec(Vector3.Transform(ShipAccess.AngularVelocity(grid), toShip)));

        if (data.Has<ControlData>())
        {
            ControlData control = data.Get<ControlData>();
            line.Append(" move=").Append(Format.Vec(control.Movement)).Append(" turn=").Append(Format.Vec(control.Rotation));
        }
        if (data.Has<AngularControlData>())
            line.Append(" wantSpin=").Append(Format.Vec(data.Get<AngularControlData>().TargetAngularVelocity));
        if (data.Has<TargetControlData>())
        {
            TargetControlData target = data.Get<TargetControlData>();
            line.Append(" aimRot=").Append(Format.Rotation(target.TargetOrientation))
                .Append(" aimInput=").Append(Format.World(target.ControlInputVector))
                .Append(" aimForward=").Append(Format.World(target.ControlForwardVector))
                .Append(" aimOperable=").Append(target.Operable);
        }

        line.Append(" drills=");
        foreach ((Entity entity, BlockInfo _, DrillComponent drill) in Drills(miner))
        {
            line.Append('[').Append('#').Append(Number(entity)).Append(' ').Append(Action(drill.CurrentAction));
            if (drill.IsDrillingVoxels)
            {
                line.Append(' ').AppendJoin(',', DrillAccess.Detected(drill)
                    .Select(p => $"{OreNames.Short(p.Key.ToString())}:{p.Value}"));
            }
            line.Append(']');
        }
        Line("DATA ", line.ToString());
    }

    private void Slow(ShipScan scan, GridInfo miner, OreProbe ore)
    {
        DEntityContext data = miner.Grid.Entity.Data;
        double mass = data.Has<RigidBodyMassProperties>() ? data.Get<RigidBodyMassProperties>().Mass : 0;
        Line("SLOW ", FormattableString.Invariant($"mass={mass:0} cargo={CargoStorage.Read(miner).Stored:0}"));
        // How much of each item is on board: its rise is the "feed" from the drills.
        Line("SLOW ", "items " + string.Join(", ",
            Items(miner).Select(i => FormattableString.Invariant($"{i.Key}:{i.Value:0.##}"))));
        if (data.Has<RigidBodyMassProperties>() && data.Has<BoundingBoxData>())
        {
            Line("SLOW ", $"centre of mass={Format.Vec(data.Get<RigidBodyMassProperties>().CenterOfMass)} " +
                          $"box centre={Format.Vec(data.Get<BoundingBoxData>().BoundingBox.Center)} (grid axes, from the grid origin)");
        }

        // Distances from the ship box centre and from the middle of the collect cuts (the front of the drills).
        Vector3D centre = ShipAccess.BoxCentre(miner.Grid);
        List<Vector3D> cuts = Drills(miner).Select(d => DrillAccess.Cut(d.Drill, true).Transform.Position).ToList();
        Vector3D front = cuts.Count == 0
            ? centre
            : cuts.Aggregate(Vector3D.Zero, (sum, p) => sum + p) / cuts.Count;

        foreach (IGrouping<string, OreFinding> group in OreSources.For(scan, miner, ore)
                     .GroupBy(f => OreNames.Short(f.Deposit.Material?.ToString()) ?? "?")
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            OreFinding nearest = group.OrderBy(f => Distance(front, f))
                .ThenBy(f => Vector3D.Distance(front, f.Deposit.Bounds.Center)).First();
            BoundingBoxD box = nearest.Deposit.Bounds;
            Line("SLOW ", FormattableString.Invariant(
                $"ore {group.Key}: frontToBoxEdge={Distance(front, nearest):0.0} frontToBoxCentre={Vector3D.Distance(front, box.Center):0.0} shipToBoxEdge={Distance(centre, nearest):0.0} ") +
                $"boxCentreFromStart={Format.World(box.Center - startPosition)} boxSize={Format.World(box.Size)}");
        }
    }

    private static double Distance(Vector3D from, OreFinding finding) =>
        RecordMath.DistanceToBox(from, finding.Deposit.Bounds.Center, finding.Deposit.Bounds.Size);

    private static SortedDictionary<string, double> Items(GridInfo miner)
    {
        SortedDictionary<string, double> amounts = new(StringComparer.Ordinal);
        foreach (BlockInfo block in miner.Blocks)
        foreach (Component component in block.Entity.Components)
        {
            if (component is not InventoryComponent inventory || !CargoStorage.IsStorage(block)) continue;
            foreach (ItemStack stack in inventory.Items)
            {
                string name = OreNames.Short(stack.Definition?.ToString()) ?? "?";
                amounts[name] = amounts.GetValueOrDefault(name) + stack.Quantity();
            }
        }
        return amounts;
    }

    private void Cargo(string when, GridInfo miner)
    {
        Line("INFO ", FormattableString.Invariant($"cargo at {when}: total mass in all inventories={CargoStorage.Read(miner).AllStored:0}"));
        foreach ((string name, double amount) in Items(miner))
            Line("INFO ", FormattableString.Invariant($"  item {name}: amount={amount:0.##}"));
    }

    private static IEnumerable<(Entity Entity, BlockInfo Block, DrillComponent Drill)> Drills(GridInfo miner)
    {
        foreach (BlockInfo block in miner.Blocks)
        {
            DrillComponent drill = block.Entity.TryGet<DrillComponent>();
            if (drill != null) yield return (block.Entity, block, drill);
        }
    }

    private int Number(Entity entity)
    {
        if (!drillNumbers.TryGetValue(entity, out int number)) drillNumbers.Add(entity, number = drillNumbers.Count + 1);
        return number;
    }

    private static string Action(DrillComponent.ToolAction action) => action switch
    {
        DrillComponent.ToolAction.Primary => "collect",
        DrillComponent.ToolAction.Secondary => "remove",
        _ => "off",
    };

    private void Changed(string what, string state)
    {
        if (lastState.TryGetValue(what, out string old) && old == state) return;
        lastState[what] = state;
        Event($"{what}: {state}");
    }

    private void Event(string message) => Line("EVENT", message);

    private void Line(string level, string message) =>
        writer.WriteLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} t={time:0.00} {level} {message}"));
}
