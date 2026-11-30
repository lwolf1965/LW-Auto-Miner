using System.Collections.Generic;
using ClientPlugin.Record;

namespace LwAutoMiner.Tests;

/// <summary>The yield probe's sums.</summary>
public static class YieldTests
{
    private static KeyValuePair<string, int>[] Voxels(string material, int count) => new[] { new KeyValuePair<string, int>(material, count) };

    public static void CollectedAndRemovedVoxelsAreSummedApart()
    {
        YieldTally tally = new();
        Assert.True(tally.IsEmpty, "new");
        tally.Step(true, Voxels("IronOre", 10), null, null, 1);
        tally.Step(true, Voxels("IronOre", 5), 30, 0.1, 1);
        tally.Step(false, Voxels("IronOre", 7), null, null, 1);
        tally.Item("Iron", 12.5);
        tally.Item("Iron", 2.5);
        string text = tally.Describe();
        Assert.True(text.Contains("collectSteps=2 removeSteps=1 scaledSteps=0"), text);
        Assert.True(text.Contains("collectVoxels={IronOre:15} removeVoxels={IronOre:7}"), text);
        Assert.True(text.Contains("formulaKg={Iron:15.0} formulaKgSum=15.0"), text);
    }

    public static void StepTimeAndCutSpeedComeFromStepsThatFollowOne()
    {
        YieldTally tally = new();
        tally.Step(true, Voxels("Stone", 1), null, null, 1);
        tally.Step(true, Voxels("Stone", 1), 20, 0.1, 0.5);
        tally.Step(true, Voxels("Stone", 1), 40, 0.1, 1);
        string text = tally.Describe();
        Assert.True(text.Contains("ticksBetweenSteps min/avg/max=20/30.0/40"), text);
        Assert.True(text.Contains("cutMovePerStep=0.100 m cutSpeed=0.200 m/s"), text);
        Assert.True(text.Contains("scaledSteps=1"), text);
    }
}
