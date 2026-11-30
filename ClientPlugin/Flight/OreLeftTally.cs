using System;
using System.Linq;

namespace ClientPlugin.Flight;

/// <summary>
/// Log only: where the cells of one ore are, seen from the drill line. For the open question what to do when the line
/// ends.
/// </summary>
internal sealed class OreLeftTally
{
    /// <summary>Distance bands in metres; the last one has no limit.</summary>
    public static readonly double[] AcrossLimits = { 3, 6, 10, 20 };

    public int Cells { get; private set; }
    public int[] ByAcross { get; } = new int[AcrossLimits.Length + 1];
    /// <summary>Behind the drill start; the three thirds of the planned length; past its end.</summary>
    public int[] ByDepth { get; } = new int[5];
    /// <summary>Up, down, left, right of the line, as the ship stood at the drill start.</summary>
    public int[] BySide { get; } = new int[4];
    public double Nearest { get; private set; } = double.PositiveInfinity;
    public double Farthest { get; private set; }

    /// <summary>
    /// <paramref name="depth"/> along the drill line from its start; <paramref name="right"/> and <paramref name="up"/>
    /// from the line, in the ship's axes at the start.
    /// </summary>
    public void Add(double depth, double right, double up, double plannedLength)
    {
        Cells++;
        double across = Math.Sqrt(right * right + up * up);
        int band = Array.FindIndex(AcrossLimits, limit => across <= limit);
        ByAcross[band < 0 ? AcrossLimits.Length : band]++;
        int part = depth < 0 ? 0 : depth > plannedLength ? 4
            : plannedLength <= 0 ? 1 : 1 + Math.Min(2, (int)(3 * depth / plannedLength));
        ByDepth[part]++;
        BySide[Math.Abs(up) >= Math.Abs(right) ? up >= 0 ? 0 : 1 : right < 0 ? 2 : 3]++;
        Nearest = Math.Min(Nearest, across);
        Farthest = Math.Max(Farthest, across);
    }

    public string Describe()
    {
        string across = string.Join(" ", ByAcross.Select((n, i) =>
            i < AcrossLimits.Length ? $"<={AcrossLimits[i]:0}m:{n}" : $">{AcrossLimits[^1]:0}m:{n}"));
        return $"cells={Cells}; from the line: {across}; nearest={(Cells > 0 ? Nearest : 0):0.0} m farthest={Farthest:0.0} m; " +
               $"along: behind:{ByDepth[0]} first:{ByDepth[1]} middle:{ByDepth[2]} last:{ByDepth[3]} beyond:{ByDepth[4]}; " +
               $"side: up:{BySide[0]} down:{BySide[1]} left:{BySide[2]} right:{BySide[3]}";
    }
}
