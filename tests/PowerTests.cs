using System;
using System.Collections.Generic;
using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class PowerTests
{
    private static PowerSample Sample(double charge, double thrust, double drill, double speed = 0) =>
        new(new Dictionary<string, double> { ["thruster 'T'"] = thrust, ["drill 'D'"] = drill },
            thrust + drill, 0, 0, thrust + drill, charge, 100, 0, 0, 0, speed);

    private static bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

    public static void FlowsTimesSecondsAddUpByGroup()
    {
        PowerTally tally = new();
        PowerSample first = Sample(100, 4, 1, 2);
        tally.Add(first, null, 0.5);
        tally.Add(Sample(97, 0, 1, 2), first, 2);
        Assert.True(Near(tally.Energy("thruster 'T'"), 2));
        Assert.True(Near(tally.Energy("drill 'D'"), 2.5));
        Assert.True(Near(tally.Drawn, 4.5));
        Assert.True(Near(tally.BatteryFlow, 4.5));
        Assert.True(Near(tally.PeakDraw, 5));
        Assert.True(Near(tally.Seconds, 2.5) && Near(tally.Metres, 5));
        Assert.True(Near(tally.ChargeUsed, 3));
    }

    public static void ANewStretchCountsTheChargeUsedSinceTheSampleBefore()
    {
        PowerSample before = Sample(90, 1, 0);
        PowerTally tally = new();
        tally.Add(Sample(88, 1, 0), before, 1);
        Assert.True(Near(tally.ChargeUsed, 2));
        Assert.True(tally.Describe().Contains("charge 90->88 of 100 (90.00%->88.00%)"), tally.Describe());
    }
}
