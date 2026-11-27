using System;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Turns the ship on the spot back to a saved orientation, roll included. No thrust input: the dampeners hold the ship.
/// </summary>
internal sealed class AlignStep
{
    private const double LogInterval = 0.25;
    private const double HoldSeconds = 1;

    private readonly string tag;
    private readonly ShipInput input;
    private readonly CubeGridComponent grid;
    private readonly Quaternion wanted;
    private readonly Vector3D startPosition;
    private double? startDegrees;
    private double seconds, stillSeconds, logAge = LogInterval;

    public AlignStep(string tag, ShipInput input, Quaternion wanted)
    {
        this.tag = tag;
        this.input = input;
        grid = input.Grid;
        this.wanted = wanted;
        startPosition = ShipAccess.Transform(grid).Position;
    }

    public StepState Tick(double dt, double motherSpeed)
    {
        seconds += dt;
        var pose = ShipAccess.Transform(grid);
        var degrees = ShipAccess.AngleDegrees(pose.Orientation, wanted);
        var turnSpeed = ShipAccess.AngularVelocity(grid).Length();
        var drift = (pose.Position - startPosition).Length();
        startDegrees ??= degrees;

        input.Check();
        if (!double.IsFinite(degrees + turnSpeed + drift)) return StepState.Fail(StopReason.Error);
        if (motherSpeed > FlightLimits.MaxMotherSpeed) return StepState.Fail(StopReason.MotherMoved);
        if (degrees > startDegrees + FlightLimits.TurnWrongWayDegrees) return StepState.Fail(StopReason.TurnFailed);
        if (drift > FlightLimits.TurnMaxDrift) return StepState.Fail(StopReason.OffLine);
        if (seconds > FlightLimits.TurnTimeLimit) return StepState.Fail(StopReason.TimeLimit);

        var (axis, radians) = Attitude.Error(pose.Orientation, wanted);
        var rate = Math.Min(FlightLimits.TurnMaxRate, FlightLimits.TurnGain * radians);
        var local = Vector3.Transform(axis * (float)rate, Quaternion.Inverse(pose.Orientation));
        if (!input.WriteTurn(local)) return StepState.Fail(StopReason.TurnFailed);

        var onTarget = degrees <= FlightLimits.TurnDoneDegrees && turnSpeed <= FlightLimits.TurnDoneRate &&
                       ShipAccess.Velocity(grid).Length() <= FlightLimits.StoppedSpeed;
        stillSeconds = onTarget ? stillSeconds + dt : 0;
        var done = stillSeconds >= HoldSeconds;

        logAge += dt;
        if (done || logAge >= LogInterval)
        {
            logAge = 0;
            FlightLog.Sample($"{tag} ALIGN t={seconds:0.00} angleLeft={degrees:0.00} turnSpeed={turnSpeed:0.0000} " +
                             $"wantedLocal=({local.X:0.0000}, {local.Y:0.0000}, {local.Z:0.0000}) drift={drift:0.000}");
        }
        if (!done) return StepState.Running;
        input.Write(Vector3.Zero);
        FlightLog.Info($"{tag} ALIGN done: start angle {startDegrees:0.00} deg, left {degrees:0.00} deg, {seconds:0.0} s, drift {drift:0.000} m");
        return StepState.Done;
    }
}
