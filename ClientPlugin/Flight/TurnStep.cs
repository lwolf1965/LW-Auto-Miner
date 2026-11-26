using System;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Turns the ship on the spot until the nose points at a world position. No thrust input: the dampeners hold the
/// ship. The shortest turn is used; roll is left as it comes.
/// </summary>
internal sealed class TurnStep
{
    private const double LogInterval = 0.25;
    private const double HoldSeconds = 1;

    private readonly string tag;
    private readonly ShipInput input;
    private readonly CubeGridComponent grid;
    private readonly Vector3 noseAxis;
    private readonly Vector3D target;
    private readonly Vector3D startPosition;
    private double? startDegrees;
    private double leastDegrees = 180;
    private double seconds, stillSeconds, logAge = LogInterval;

    public TurnStep(string tag, ShipInput input, Vector3 noseAxis, Vector3D target)
    {
        this.tag = tag;
        this.input = input;
        grid = input.Grid;
        this.noseAxis = noseAxis;
        this.target = target;
        startPosition = ShipAccess.Transform(grid).Position;
    }

    public StepState Tick(double dt, double motherSpeed)
    {
        seconds += dt;
        var pose = ShipAccess.Transform(grid);
        var nose = Vector3.Transform(noseAxis, pose.Orientation);
        var wanted = Vector3.Normalize((Vector3)(target - ShipAccess.BoxCentre(grid)));
        var cross = Vector3.Cross(nose, wanted);
        var radians = Math.Atan2(cross.Length(), Vector3.Dot(nose, wanted));
        var degrees = radians * 180 / Math.PI;
        var turnSpeed = ShipAccess.AngularVelocity(grid).Length();
        var drift = (pose.Position - startPosition).Length();
        startDegrees ??= degrees;
        leastDegrees = Math.Min(leastDegrees, degrees);

        input.Check();
        if (!double.IsFinite(degrees + turnSpeed + drift)) return StepState.Fail(StopReason.Error);
        if (motherSpeed > FlightLimits.MaxMotherSpeed) return StepState.Fail(StopReason.MotherMoved);
        if (degrees > leastDegrees + FlightLimits.TurnWrongWayDegrees) return StepState.Fail(StopReason.TurnFailed);
        if (drift > FlightLimits.TurnMaxDrift) return StepState.Fail(StopReason.OffLine);
        if (seconds > FlightLimits.TurnTimeLimit) return StepState.Fail(StopReason.TimeLimit);

        // Right behind the nose there is no single shortest way: turn around a ship axis across the nose.
        var turnAxis = cross.Length() > 0.001f ? Vector3.Normalize(cross) : Vector3.Transform(ShipAxes.SideAxes(noseAxis).A, pose.Orientation);
        var rate = Math.Min(FlightLimits.TurnMaxRate, FlightLimits.TurnGain * radians);
        var local = Vector3.Transform(turnAxis * (float)rate, Quaternion.Inverse(pose.Orientation));
        if (!input.WriteTurn(local)) return StepState.Fail(StopReason.TurnFailed);

        var onTarget = degrees <= FlightLimits.TurnDoneDegrees && turnSpeed <= FlightLimits.TurnDoneRate &&
                       ShipAccess.Velocity(grid).Length() <= FlightLimits.StoppedSpeed;
        stillSeconds = onTarget ? stillSeconds + dt : 0;
        var done = stillSeconds >= HoldSeconds;

        logAge += dt;
        if (done || logAge >= LogInterval)
        {
            logAge = 0;
            FlightLog.Sample($"{tag} TURN t={seconds:0.00} angleLeft={degrees:0.00} turnSpeed={turnSpeed:0.0000} " +
                             $"wantedLocal=({local.X:0.0000}, {local.Y:0.0000}, {local.Z:0.0000}) drift={drift:0.000} " +
                             $"speed={ShipAccess.Velocity(grid).Length():0.000}");
        }
        if (!done) return StepState.Running;
        input.Write(Vector3.Zero);
        FlightLog.Info($"{tag} TURN done: start angle {startDegrees:0.0} deg, left {degrees:0.00} deg, {seconds:0.0} s, drift {drift:0.00} m");
        return StepState.Done;
    }
}
