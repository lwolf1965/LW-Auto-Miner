using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using ClientPlugin.Flight;
using ClientPlugin.Probe;
using HarmonyLib;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Voxels.Components;
using Keen.VRage.Voxels.Definitions;

namespace ClientPlugin.Record;

/// <summary>
/// Log only (YIELD lines): the game's ore values, and for every mining step of every drill what the game counted.
/// The items by the game's formula (voxels x yield, drill conversions, step scale, mass per unit) are summed per ship
/// and set against what the ship's storage really gained. A gap between the two means the formula misses something.
/// </summary>
internal static class YieldProbe
{
    private const double LineSeconds = 5;
    /// <summary>A pause this long ends a run; the next step starts new totals.</summary>
    private const double RunPauseSeconds = 60;
    private const int FirstStepsLogged = 12; // per drill, one line each

    private sealed class DrillState
    {
        public long Tick, LastStepTick;
        public bool HasStep;
        public bool LastCollect;
        public Vector3D LastCut;
        public int Logged;
        public string Name;
        public Ship Ship;
    }

    private sealed class Ship
    {
        public CubeGridComponent Grid;
        public string Name;
        public YieldTally Window = new(), Run = new();
        public long LastSeen, NextLine;
        public double? StartKg, LineKg;
    }

    private static readonly object Gate = new(); // the game may mine on worker threads
    private static ConditionalWeakTable<DrillComponent, DrillState> drills = new();
    private static readonly Dictionary<object, Ship> Ships = new();
    private static readonly HashSet<DrillDefinition> DescribedDrills = new();
    private static WeakReference<VoxelMaterialGameDefinitionPostProcessor> describedMaterials;
    private static bool failed;
    private static bool installed;

    private static AccessTools.FieldRef<DrillComponent, VoxelMaterialGameDefinitionPostProcessor> materialsField;
    private static Func<DrillComponent, VoxelStorageComponentBase> storageOf;

    /// <summary>Patched on its own, so a game change here cannot stop the other patches.</summary>
    public static void Install(Harmony harmony)
    {
        try
        {
            materialsField = AccessTools.FieldRefAccess<DrillComponent, VoxelMaterialGameDefinitionPostProcessor>("_gameMaterials");
            storageOf = AccessTools.MethodDelegate<Func<DrillComponent, VoxelStorageComponentBase>>(
                AccessTools.PropertyGetter(typeof(DrillComponent), "CurrentVoxelStorage"));
            harmony.Patch(AccessTools.Method(typeof(DrillComponent), "Drill", new[] { typeof(bool) }),
                prefix: new HarmonyMethod(typeof(YieldProbe), nameof(DrillPrefix)));
            harmony.Patch(AccessTools.Method(typeof(DrillComponent), "Mine", new[] { typeof(bool) }),
                postfix: new HarmonyMethod(typeof(YieldProbe), nameof(MinePostfix)));
            installed = true;
            FlightLog.Info("YIELD probe installed.");
        }
        catch (Exception e)
        {
            failed = true;
            FlightLog.Error("YIELD probe not installed: " + e);
        }
    }

    /// <summary>Once per game tick for each active drill.</summary>
    private static void DrillPrefix(DrillComponent __instance)
    {
        if (failed) return;
        try
        {
            lock (Gate)
            {
                DescribeMaterials(__instance);
                DrillState state = StateOf(__instance);
                state.Tick++;
                state.Ship.LastSeen = Stopwatch.GetTimestamp();
            }
        }
        catch (Exception e)
        {
            Stop(e);
        }
    }

    // __result is the boxed tuple (Mined, ContentChanged, YieldScale); the type of Mined is not named (CS0433, see DrillAccess).
    private static void MinePostfix(DrillComponent __instance, bool __0, object __result)
    {
        if (failed) return;
        try
        {
            ITuple result = (ITuple)__result;
            lock (Gate) Step(__instance, __0, (IReadOnlyDictionary<VoxelMaterialDefinition, int>)result[0], (float)result[2]);
        }
        catch (Exception e)
        {
            Stop(e);
        }
    }

    private static void Step(DrillComponent drill, bool collect, IReadOnlyDictionary<VoxelMaterialDefinition, int> mined,
        float yieldScale)
    {
        DrillState state = StateOf(drill);
        VoxelMaterialGameDefinitionPostProcessor materials = materialsField(drill);
        DrillDefinition definition = DrillAccess.Definition(drill);
        List<KeyValuePair<string, int>> voxels = new();
        Dictionary<ItemDefinition, FixedPoint> items = new();
        double seconds = 0;
        foreach ((VoxelMaterialDefinition material, int count) in mined)
        {
            voxels.Add(new(MaterialName(material), count));
            VoxelMaterialGameDefinition game = materials.Get(material);
            seconds = Math.Max(seconds, game.DrillTime.TotalSeconds);
            if (collect) AddYield(definition, game, count, items);
        }

        Vector3D cut = DrillAccess.Cut(drill, collect).Transform.Position;
        // A step after a change of action or a long pause does not tell the step time or the speed.
        bool follows = state.HasStep && state.LastCollect == collect && state.Tick - state.LastStepTick < 600;
        int? ticks = follows ? (int)(state.Tick - state.LastStepTick) : null;
        double? move = follows ? (cut - state.LastCut).Length() : null;
        state.HasStep = true;
        state.LastCollect = collect;
        state.LastStepTick = state.Tick;
        state.LastCut = cut;

        state.Ship.Window.Step(collect, voxels, ticks, move, yieldScale);
        state.Ship.Run.Step(collect, voxels, ticks, move, yieldScale);
        List<string> stepItems = new();
        foreach ((ItemDefinition item, FixedPoint amount) in items)
        {
            // as the game does it: the amount is cut by the step scale, then the mass follows from the item
            FixedPoint added = yieldScale < 1 ? amount * (FixedPoint)yieldScale : amount;
            double kg = Number(added * item.MassPerUnit);
            string name = OreNames.Short(item.ToString()) ?? "?";
            state.Ship.Window.Item(name, kg);
            state.Ship.Run.Item(name, kg);
            stepItems.Add(string.Create(CultureInfo.InvariantCulture, $"{name}:{Number(added):0.###} units={kg:0.###} kg"));
        }

        if (state.Logged >= FirstStepsLogged) return;
        state.Logged++;
        FlightLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"YIELD STEP ship='{state.Ship.Name}' drill='{state.Name}' action={(collect ? "collect" : "remove")} ") +
            string.Create(CultureInfo.InvariantCulture,
                $"ticks={(ticks?.ToString(CultureInfo.InvariantCulture) ?? "first")} cutMove={(move ?? 0):0.0000} m ") +
            string.Create(CultureInfo.InvariantCulture,
                $"longestDrillTime={seconds:0.####} s yieldScale={yieldScale:0.####} voxelSize={storageOf(drill)?.VoxelSize ?? 0} ") +
            $"voxels={{{string.Join(", ", voxels.Select(v => $"{v.Key}:{v.Value}"))}}} items={{{string.Join(", ", stepItems)}}}");
    }

    private static void AddYield(DrillDefinition drill, VoxelMaterialGameDefinition material, int voxels,
        Dictionary<ItemDefinition, FixedPoint> items)
    {
        ItemDefinition type = material.YieldType;
        if (type == null) return;
        FixedPoint amount = (FixedPoint)material.YieldAmountPerM * voxels;
        if (drill.AutoConversions.TryGetValue(type, out ItemRecipeDefinition recipe))
        {
            FixedPoint times = amount / recipe.Inputs[0].Amount;
            foreach (ItemAmount output in recipe.Outputs)
                items[output.Item] = items.GetValueOrDefault(output.Item) + output.Amount * times;
        }
        else items[type] = items.GetValueOrDefault(type) + amount;
    }

    private static DrillState StateOf(DrillComponent drill)
    {
        if (drills.TryGetValue(drill, out DrillState state) && Ships.ContainsValue(state.Ship)) return state;

        FunctionalBlockComponent block = drill.Entity.TryGet<FunctionalBlockComponent>();
        CubeGridComponent grid = block?.Grid;
        object key = (object)grid ?? drill;
        if (!Ships.TryGetValue(key, out Ship ship))
        {
            long now = Stopwatch.GetTimestamp();
            ship = new Ship
            {
                Grid = grid,
                Name = grid?.DisplayName.EvaluateText() ?? "(not a ship)",
                LastSeen = now,
                NextLine = now + TickTime.Ticks(LineSeconds),
            };
            Ships.Add(key, ship);
        }
        state ??= new DrillState();
        state.Ship = ship;
        state.HasStep = false;
        state.Name = block?.DisplayName.EvaluateText() ?? drill.GetType().Name;
        drills.AddOrUpdate(drill, state);
        DescribeDrill(drill, state.Name);
        return state;
    }

    /// <summary>All ores and rocks at once, so values are known for ores that were never mined.</summary>
    private static void DescribeMaterials(DrillComponent drill)
    {
        VoxelMaterialGameDefinitionPostProcessor game = materialsField(drill);
        if (describedMaterials != null && describedMaterials.TryGetTarget(out VoxelMaterialGameDefinitionPostProcessor done) &&
            ReferenceEquals(done, game)) return;
        describedMaterials = new WeakReference<VoxelMaterialGameDefinitionPostProcessor>(game);
        VoxelMaterialDefinitionPostProcessor materials =
            Singleton<DefinitionManager>.Instance.GetPostProcessor<VoxelMaterialDefinitionPostProcessor>();
        for (int index = 0; index < byte.MaxValue; index++)
        {
            if (!materials.TryGetMaterialByIndex((byte)index, out VoxelMaterialDefinition material) || material == null)
                continue;
            VoxelMaterialGameDefinition values = game.Get(material);
            ItemDefinition item = values?.YieldType;
            FlightLog.Info(string.Create(CultureInfo.InvariantCulture,
                $"YIELD MATERIAL index={index} name={MaterialName(material)} yieldItem={OreNames.Short(item?.ToString()) ?? "none"} ") +
                string.Create(CultureInfo.InvariantCulture,
                    $"yieldAmountPerM={values?.YieldAmountPerM ?? 0} massPerUnit={(item == null ? 0 : Number(item.MassPerUnit))} ") +
                string.Create(CultureInfo.InvariantCulture,
                    $"drillTime={values?.DrillTime.TotalSeconds ?? 0:0.####} s"));
        }
    }

    private static void DescribeDrill(DrillComponent drill, string name)
    {
        DrillDefinition definition = DrillAccess.Definition(drill);
        if (!DescribedDrills.Add(definition)) return;
        List<string> conversions = new();
        foreach ((ItemDefinition from, ItemRecipeDefinition recipe) in definition.AutoConversions)
        {
            conversions.Add(string.Join(" + ", recipe.Inputs.Select(Amount)) + " -> " +
                            string.Join(" + ", recipe.Outputs.Select(Amount)) +
                            $" (for {OreNames.Short(from.ToString())})");
        }
        FlightLog.Info(string.Create(CultureInfo.InvariantCulture,
            $"YIELD DRILL block='{name}' definition='{definition}' collectTimeModifier={definition.PrimaryDrillingTimeModifier} ") +
            string.Create(CultureInfo.InvariantCulture,
                $"removeTimeModifier={definition.SecondaryDrillingTimeModifier} ") +
            $"collectShape=({DrillAccess.Size(definition.PrimaryBrushShape)}) " +
            $"removeShape=({DrillAccess.Size(definition.SecondaryBrushShape)}) " +
            $"autoConversions=[{string.Join("; ", conversions)}]");
    }

    private static string Amount(ItemAmount amount) => string.Create(CultureInfo.InvariantCulture,
        $"{Number(amount.Amount)} {OreNames.Short(amount.Item?.ToString())}(massPerUnit={(amount.Item == null ? 0 : Number(amount.Item.MassPerUnit))})");

    private static string MaterialName(VoxelMaterialDefinition material) => OreNames.Short(material.ToString()) ?? "?";

    private static double Number(FixedPoint value) => (double)value;

    /// <summary>On the server's update thread: the storage may be read here.</summary>
    public static void OnUpdate(Session session, bool updateLifetime)
    {
        if (!installed || failed || !updateLifetime) return;
        try
        {
            if (!ServerWorld.TryFind(session, out _, out _)) return;
            ShipScan scan = ProbeEngine.ScanOf(session);
            lock (Gate)
            {
                long now = Stopwatch.GetTimestamp();
                List<object> ended = null;
                foreach ((object key, Ship ship) in Ships)
                {
                    GridInfo grid = scan?.Grids.FirstOrDefault(g => ReferenceEquals(g.Grid, ship.Grid));
                    // the first value is read before the drills' first step
                    if (ship.StartKg == null && grid != null) ship.StartKg = ship.LineKg = CargoStorage.Read(grid).Stored;
                    bool end = now - ship.LastSeen > TickTime.Ticks(RunPauseSeconds);
                    if (!end && now < ship.NextLine) continue;
                    ship.NextLine = now + TickTime.Ticks(LineSeconds);
                    if (!ship.Window.IsEmpty) Write(ship, grid, "YIELD WINDOW", ship.Window, ship.LineKg);
                    if (!ship.Window.IsEmpty || end && !ship.Run.IsEmpty)
                        Write(ship, grid, end ? "YIELD RUN END" : "YIELD RUN", ship.Run, ship.StartKg);
                    ship.Window = new YieldTally();
                    if (grid != null) ship.LineKg = CargoStorage.Read(grid).Stored;
                    if (end) (ended ??= new List<object>()).Add(key);
                }
                if (ended == null) return;
                foreach (object key in ended) Ships.Remove(key);
            }
        }
        catch (Exception e)
        {
            Stop(e);
        }
    }

    private static void Write(Ship ship, GridInfo grid, string title, YieldTally tally, double? fromKg)
    {
        string cargo = "storage=not read";
        if (grid != null)
        {
            double stored = CargoStorage.Read(grid).Stored;
            cargo = string.Create(CultureInfo.InvariantCulture, $"storageKg={stored:0.0}");
            if (fromKg is { } from)
            {
                double gain = stored - from;
                cargo += string.Create(CultureInfo.InvariantCulture, $" storageGainKg={gain:0.0}");
                if (tally.ItemKg > 0)
                    cargo += string.Create(CultureInfo.InvariantCulture, $" gain/formula={gain / tally.ItemKg:0.000}");
            }
        }
        FlightLog.Info($"{title} ship='{ship.Name}' {tally.Describe()} {cargo}");
    }

    private static void Stop(Exception e)
    {
        failed = true;
        FlightLog.Error("YIELD probe stopped: " + e);
    }
}
