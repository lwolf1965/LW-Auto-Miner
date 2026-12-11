using System;
using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class FlightMathTests
{
    private static readonly LegProfile Leg = MiningScenario.Departure;
    private static readonly FlightSample Good = new(Along: 5, SpeedAlong: 1, Speed: 1, SideDrift: 0, RotationDegrees: 0, MotherSpeed: 0, Seconds: 5);

    private static void Stops(StopReason expected, FlightSample sample) =>
        Assert.Equal(expected, FlightMath.CheckLimits(sample, Leg, 0.25), expected.ToString());

    public static void NormalFlightIsNotStopped() => Stops(StopReason.None, Good);

    public static void EveryLimitStops()
    {
        Stops(StopReason.MotherMoved, Good with { MotherSpeed = 0.11 });
        Stops(StopReason.TooFast, Good with { Speed = 2.6 });
        Stops(StopReason.OffLine, Good with { SideDrift = 0.31 });
        Stops(StopReason.Rotated, Good with { RotationDegrees = 3.1 });
        Stops(StopReason.WrongWay, Good with { Along = -0.31 });
        Stops(StopReason.TimeLimit, Good with { Seconds = FlightLimits.TimeLimit(Leg, 0.25) + 0.1 });
    }

    public static void BrokenNumbersStop()
    {
        Stops(StopReason.Error, Good with { Along = double.NaN });
        Stops(StopReason.Error, Good with { SideDrift = double.PositiveInfinity });
        Stops(StopReason.Error, Good with { MotherSpeed = double.NaN });
    }

    public static void LightShipPlansTheMaximum() =>
        Assert.Equal(FlightLimits.MaxPlannedAcceleration, FlightMath.PlanAcceleration(14_000, 82_000, 82_000));

    public static void HeavyShipPlansFromTheWeakerSide()
    {
        double planned = FlightMath.PlanAcceleration(120_000, 90_000, 60_000);
        Assert.True(Math.Abs(planned - 0.8 * 0.3 * 60_000 / 120_000) < 1e-12, planned.ToString());
    }

    public static void TargetSpeedKeepsTheCapAndStopsOnArrival()
    {
        Assert.Equal(10.0, FlightMath.TargetSpeed(1_000, 10, 0.25));
        Assert.Equal(0.0, FlightMath.TargetSpeed(0.05, 10, 0.25));
        Assert.Equal(FlightLimits.CreepSpeed, FlightMath.TargetSpeed(0.0501, 10, 0.001));
    }

    public static void HardBrakingOnlyWhenTheStopPointIsTooClose()
    {
        Assert.False(FlightMath.MustBrakeHard(remaining: 200, speedAlong: 10));
        Assert.True(FlightMath.MustBrakeHard(remaining: 50, speedAlong: 10));
        Assert.False(FlightMath.MustBrakeHard(remaining: 0, speedAlong: 0.05), "creeping is not hard braking");
    }

    public static void OnlyALegThatAllowsMoreBrakesHarder()
    {
        Assert.Equal(FlightLimits.MaxCorrection, FlightMath.BrakeLimit(FlightLimits.MaxPlannedAcceleration), "as before");
        Assert.Equal(FlightLimits.MaxCorrection, FlightMath.BrakeLimit(0.1), "heavy ship");
        double most = MiningScenario.FastBack(40).MaxAcceleration;
        Assert.Equal(0.5, FlightMath.PlanAcceleration(38_000, 165_000, 165_000, most), "light ship on the fast way back");
        Assert.Equal(1.0, FlightMath.BrakeLimit(0.5));
        Assert.Equal(FlightLimits.MaxPlannedAcceleration, MiningScenario.TunnelEntry(40).MaxAcceleration, "forward unchanged");
    }

    public static void InputNeverFallsIntoTheDampenerDeadBand()
    {
        foreach (double acceleration in new[] { 0.0, 1e-9, -1e-9, 0.00001, -0.00001 })
        {
            Assert.True(FlightMath.TryInput(acceleration, 15_000, 60_000, 60_000, out float input));
            Assert.True(Math.Abs(input) > 0.001f, $"input {input} for {acceleration}");
        }
    }

    public static void InputIsCappedAndNeedsThrustOnTheRightSide()
    {
        Assert.True(FlightMath.TryInput(100, 15_000, 60_000, 60_000, out float forward));
        Assert.Equal((float)FlightLimits.MaxInput, forward);
        Assert.True(FlightMath.TryInput(-100, 15_000, 60_000, 60_000, out float back));
        Assert.Equal(-(float)FlightLimits.MaxInput, back);
        Assert.False(FlightMath.TryInput(0.2, 15_000, 0, 60_000, out _), "no forward thrust");
        Assert.False(FlightMath.TryInput(-0.2, 15_000, 60_000, 0, out _), "no backward thrust");
        Assert.False(FlightMath.TryInput(0.2, 0, 60_000, 60_000, out _), "no mass");
    }

    public static void SideCorrectionEngagesAndReleasesWithAGap()
    {
        bool engaged = false;
        Assert.Equal(0.0, FlightMath.SideAcceleration(0.04, 0, ref engaged), "under the engage offset");
        Assert.True(FlightMath.SideAcceleration(0.06, 0, ref engaged) < 0, "pushes back");
        Assert.True(FlightMath.SideAcceleration(0.03, 0, ref engaged) < 0, "stays on between the two offsets");
        Assert.Equal(0.0, FlightMath.SideAcceleration(0.01, 0, ref engaged));
        Assert.False(engaged);
    }

    /// <summary>
    /// A one-line ship with ideal thrust and no game rules. It checks that the controller arrives and stops by itself;
    /// it is not proof that the game does the same.
    /// </summary>
    public static void ControllerArrivesOnAnIdealLine()
    {
        foreach (LegProfile leg in new[] { MiningScenario.Departure, MiningScenario.Approach(370), MiningScenario.Approach(1_000),
                     MiningScenario.BackOut(15), MiningScenario.BackOut(1), MiningScenario.BackOut(90),
                     MiningScenario.Drilling(115), MiningScenario.Drilling(2), MiningScenario.ReturnCollected(16),
                     MiningScenario.FastBack(10), MiningScenario.FastBack(43), MiningScenario.FastBack(400),
                     MiningScenario.TunnelEntry(43) })
        foreach (double mass in new[] { 15_000.0, 70_000.0 })
        {
            const double thrust = 53_702, dt = FlightLimits.SimulationStep;
            double planned = FlightMath.PlanAcceleration(mass, thrust, thrust, leg.MaxAcceleration);
            double along = 0, speed = 0, top = 0, seconds = 0;
            while (leg.Length - along > FlightLimits.ArriveDistance && !FlightMath.MustBrakeHard(leg.Length - along, speed, planned))
            {
                double wanted = FlightMath.Acceleration(leg.Length - along, speed, leg.SpeedCap, planned);
                Assert.True(FlightMath.TryInput(wanted, mass, thrust, thrust, out float input));
                speed += input * thrust / mass * dt;
                along += speed * dt;
                seconds += dt;
                top = Math.Max(top, speed);
                if (seconds > FlightLimits.TimeLimit(leg, planned)) break;
            }
            string what = $"{leg.Length} m at {mass} kg";
            Assert.True(seconds <= FlightLimits.TimeLimit(leg, planned), what + ": time limit");
            Assert.True(top <= leg.AbortSpeed, what + $": top speed {top:0.00}");
            Assert.True(Math.Abs(leg.Length - along) < 0.3, what + $": ended at {along:0.000}");
            // The braking curve has this speed where the leg arrives; the dampeners take the rest.
            double arriving = Math.Max(0.2, Math.Sqrt(2 * planned * FlightLimits.ArriveDistance));
            Assert.True(speed < arriving, what + $": still moving {speed:0.000}");
        }
    }
}

public static class ScenarioAndTextTests
{
    public static void LonesScenarioNumbers()
    {
        Assert.Equal(20.0, MiningScenario.Departure.Length, "up and away");
        Assert.Equal(10.0, MiningScenario.ApproachSpeedCap, "speed Lone chose");
        Assert.Equal(10.0, MiningScenario.RockStandOff, "stop before rock");
        Assert.True(MiningScenario.ApproachAbortSpeed < 20, "no collision damage below 20 m/s (Lone)");
    }

    public static void ProgressTextsStayInsideTheLeg()
    {
        Assert.Equal("Moving 0 / 20 m", FlightText.Travelling(-0.2, 20));
        Assert.Equal("Moving 120 / 418 m", FlightText.Travelling(120.2, 418));
        Assert.Equal("Moving 418 / 418 m", FlightText.Travelling(500, 418));
    }

    public static void ApprovedTexts()
    {
        Assert.Equal("Not ready: drill direction unclear", FlightText.Refused(new StartRefusal(StartProblem.DrillDirectionUnclear)));
        Assert.Equal("Not ready: Fill the hydrogen tanks first (12% of 30%)",
            FlightText.Refused(new StartRefusal(StartProblem.LowHydrogen, Hydrogen: 0.12)));
        Assert.True(HydrogenRule.Enough(null));
        Assert.True(HydrogenRule.Enough(0.30));
        Assert.True(!HydrogenRule.Enough(0.299));
        Assert.True(!HydrogenRule.Enough(0.0));
        Assert.Equal("Not ready: no antenna", FlightText.Refused(new StartRefusal(StartProblem.NoAntenna)));
        Assert.Equal("Not ready: no ore detector", FlightText.Refused(new StartRefusal(StartProblem.NoOreDetector)));
        Assert.Equal("Stopped: obstacle - Asteroid", FlightText.Stopped(StopReason.Obstacle, "obstacle - Asteroid"));
        Assert.Equal("Stopped: emergency stop (F3)", FlightText.Stopped(StopReason.Emergency));
        Assert.Equal("Unload waiting", FlightText.UnloadWaiting);
        Assert.Equal("Done, docked", FlightText.Done);
        Assert.Equal("Docking", FlightText.Docking);
        Assert.Equal("Returning 70 / 400 m", FlightText.Returning(70.2, 400));
        Assert.Equal("Stopped: docking failed", FlightText.Stopped(StopReason.DockingFailed));
    }

    /// <summary>A new stop reason without its own text would show as "error".</summary>
    public static void EveryStopReasonHasItsOwnText()
    {
        string fallback = FlightText.Describe(StopReason.Error);
        foreach (StopReason reason in Enum.GetValues<StopReason>())
        {
            if (reason is StopReason.None or StopReason.Error) continue;
            Assert.True(FlightText.Describe(reason) != fallback, reason + " has no text");
        }
    }

    /// <summary>M1, 11 Dec: 137 t on 107 kN to the side. At the share 0.3 it gets 0.235 m/s2, under the game's 0.3, so the side correction did nothing.</summary>
    public static void TheInputCapFollowsTheMassAndThrustOfThisStep()
    {
        const double thrust = 107_404;
        Assert.True(FlightMath.TryInput(0.6, 137_128, thrust, thrust, out float loaded), "loaded");
        Assert.True(loaded * thrust / 137_128 > 0.3, $"loaded ship gets {loaded * thrust / 137_128:0.000} m/s2");
        Assert.True(loaded <= FlightLimits.MaxHeavyInput, $"loaded {loaded}");
        Assert.True(FlightMath.TryInput(5, 20_000, thrust, thrust, out float empty), "empty");
        Assert.Near(0.3, empty, "the same ship without cargo keeps the cap");
        Assert.True(FlightMath.TryInput(0.6, 137_128, 2 * thrust, 2 * thrust, out float stronger), "two times the engines");
        Assert.True(stronger < loaded, $"more engines, a smaller share ({stronger} against {loaded})");
        Assert.True(FlightMath.TryInput(-100, 137_128, thrust, thrust, out float hard), "hard braking");
        Assert.Near(-FlightLimits.InputCap(137_128, thrust), hard, "the cap works both ways");
    }
}
