using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ClientPlugin.Record;

/// <summary>Sums of one ship's mining steps (no game types). A "voxel" is one unit as the game counts it.</summary>
internal sealed class YieldTally
{
    public int CollectSteps { get; private set; }
    public int RemoveSteps { get; private set; }
    /// <summary>Collect steps in which the game lowered the yield because the cut touched several voxel bodies.</summary>
    public int ScaledSteps { get; private set; }
    public double ItemKg { get; private set; }

    private readonly SortedDictionary<string, long> collected = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, long> removed = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, double> itemKg = new(StringComparer.Ordinal);
    private int gaps, minGap = int.MaxValue, maxGap, moves;
    private long gapSum;
    private double moveSum;

    public bool IsEmpty => CollectSteps == 0 && RemoveSteps == 0;

    /// <summary>One mining step of one drill.</summary>
    /// <param name="ticks">Game ticks since this drill's step before; null for its first step.</param>
    /// <param name="move">How far this drill's cut moved since then, in metres; null for its first step.</param>
    public void Step(bool collect, IEnumerable<KeyValuePair<string, int>> voxels, int? ticks, double? move,
        double yieldScale)
    {
        if (collect) CollectSteps++;
        else RemoveSteps++;
        if (collect && yieldScale < 1) ScaledSteps++;
        SortedDictionary<string, long> target = collect ? collected : removed;
        foreach ((string material, int count) in voxels)
            target[material] = target.GetValueOrDefault(material) + count;
        if (ticks is { } gap)
        {
            gaps++;
            gapSum += gap;
            minGap = Math.Min(minGap, gap);
            maxGap = Math.Max(maxGap, gap);
        }
        if (move is { } metres)
        {
            moves++;
            moveSum += metres;
        }
    }

    /// <summary>What one collect step yields by the formula.</summary>
    public void Item(string item, double kg)
    {
        itemKg[item] = itemKg.GetValueOrDefault(item) + kg;
        ItemKg += kg;
    }

    public string Describe()
    {
        StringBuilder text = new();
        text.Append(CultureInfo.InvariantCulture,
            $"collectSteps={CollectSteps} removeSteps={RemoveSteps} scaledSteps={ScaledSteps}");
        if (gaps > 0)
            text.Append(CultureInfo.InvariantCulture,
                $" ticksBetweenSteps min/avg/max={minGap}/{(double)gapSum / gaps:0.0}/{maxGap}");
        if (moves > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $" cutMovePerStep={moveSum / moves:0.000} m");
            if (gapSum > 0)
                text.Append(CultureInfo.InvariantCulture,
                    $" cutSpeed={moveSum / moves / ((double)gapSum / gaps / 60):0.000} m/s");
        }
        text.Append(" collectVoxels={").Append(Join(collected)).Append('}');
        text.Append(" removeVoxels={").Append(Join(removed)).Append('}');
        text.Append(" formulaKg={").Append(string.Join(", ", itemKg.Select(p =>
            string.Create(CultureInfo.InvariantCulture, $"{p.Key}:{p.Value:0.0}")))).Append('}');
        text.Append(CultureInfo.InvariantCulture, $" formulaKgSum={ItemKg:0.0}");
        return text.ToString();
    }

    private static string Join(SortedDictionary<string, long> values) =>
        string.Join(", ", values.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Key}:{p.Value}")));
}
