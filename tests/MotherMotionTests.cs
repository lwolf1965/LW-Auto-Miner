using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class MotherMotionTests
{
    private const double Frame = 1.0 / 60;

    public static void ShortJumpsOfTheSpeedReadingDoNotCountAsMovement()
    {
        MotherMotion motion = new();
        for (int i = 0; i < 200; i++)
        {
            for (int f = 0; f < 3; f++)
                Assert.True(motion.Counted(0.191, Frame, out _) <= FlightLimits.MaxMotherSpeed, "three frames");
            Assert.Equal(0.04, motion.Counted(0.04, Frame, out IgnoredBurst? burst), "below the limit as it is");
            Assert.True(burst is { Peak: 0.191, Seconds: < 0.06 }, "the jump is reported once");
        }
    }

    public static void ASpeedAboveTheLimitCountsAfterHalfASecondWithoutABreak()
    {
        MotherMotion motion = new();
        Assert.True(motion.Counted(0.3, 0.45, out _) <= FlightLimits.MaxMotherSpeed, "not yet");
        Assert.Equal(0.3, motion.Counted(0.3, 0.06, out _), "moving");
        Assert.Equal(0.3, motion.Counted(0.3, Frame, out _), "still moving");
        motion.Counted(0, Frame, out IgnoredBurst? burst);
        Assert.True(burst == null, "a movement that counted was not ignored");
        Assert.True(motion.Counted(0.3, 0.45, out _) <= FlightLimits.MaxMotherSpeed, "counted from the start");
    }

    public static void ASpeedThatIsNotANumberIsPassedOnAtOnce()
    {
        Assert.True(double.IsNaN(new MotherMotion().Counted(double.NaN, Frame, out _)), "not hidden");
    }
}
