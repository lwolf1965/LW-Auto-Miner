using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using System;

namespace ClientPlugin.Flight;

/// <summary>
/// A turn of the ship on the spot, with its limits. No thrust input: the dampeners hold the ship. Done when the ship has
/// been still on the target for a moment. What the target is, the derived turn says.
/// </summary>
internal abstract class SpotTurn
{
    private const double LogInterval = 0.25;
    private const double HoldSeconds = 1;

    /// <summary>The way still to turn: its size, and the world axis to turn around.</summary>
    protected readonly record struct TurnError(double Degrees, double Radians, Vector3 Axis);

    private readonly string tag;
    private readonly ShipInput input;
    private readonly Vector3D startPosition;
    private double? startDegrees;
    private double stillSeconds, logAge = LogInterval;

    protected SpotTurn(string tag, ShipInput input)
    {
        this.tag = tag;
        this.input = input;
        Grid = input.Grid;
        startPosition = ShipAccess.ShipTransform(Grid).Position;
    }

    protected CubeGridComponent Grid { get; }

    protected double Seconds { get; private set; }

    /// <summary>The name of the turn in the log.</summary>
    protected abstract string Name { get; }

    protected abstract TurnError Measure(WorldTransform pose);

    /// <summary>The angle left must not grow past this one by more than the wrong-way limit.</summary>
    protected abstract double WrongWayFrom(double degrees, double startDegrees);

    protected abstract string DoneText(double startDegrees, double degreesLeft, double drift);

    /// <summary>What a derived turn adds at the end of its sample lines.</summary>
    protected virtual string SampleEnd() => "";

    private readonly record struct Reading(double Degrees, float TurnSpeed, double Drift);

    public StepState Tick(double dt, double motherSpeed)
    {
        Seconds += dt;
        WorldTransform pose = ShipAccess.ShipTransform(Grid);
        TurnError error = Measure(pose);
        Reading reading = new(error.Degrees, ShipAccess.AngularVelocity(Grid).Length(),
            (pose.Position - startPosition).Length());
        startDegrees ??= reading.Degrees;
        double wrongWayFrom = WrongWayFrom(reading.Degrees, startDegrees.Value);

        input.Check();
        StopReason limit = LimitHit(reading, motherSpeed, wrongWayFrom);
        if (limit != StopReason.None) return StepState.Fail(limit);

        double rate = Math.Min(FlightLimits.TurnMaxRate, FlightLimits.TurnGain * error.Radians);
        Vector3 local = Vector3.Transform(error.Axis.Times(rate), Quaternion.Inverse(pose.Orientation));
        if (!input.WriteTurn(local)) return StepState.Fail(StopReason.TurnFailed);

        bool done = HeldOnTarget(dt, reading);
        Sample(dt, done, reading, local);
        if (!done) return StepState.Running;
        input.Write(Vector3.Zero);
        FlightLog.Info($"{tag} {Name} done: {DoneText(startDegrees.Value, reading.Degrees, reading.Drift)}");
        return StepState.Done;
    }

    private StopReason LimitHit(in Reading reading, double motherSpeed, double wrongWayFrom)
    {
        if (!double.IsFinite(reading.Degrees + reading.TurnSpeed + reading.Drift)) return StopReason.Error;
        if (motherSpeed > FlightLimits.MaxMotherSpeed) return StopReason.MotherMoved;
        if (reading.Degrees > wrongWayFrom + FlightLimits.TurnWrongWayDegrees) return StopReason.TurnFailed;
        if (reading.Drift > FlightLimits.TurnMaxDrift) return StopReason.OffLine;
        return Seconds > FlightLimits.TurnTimeLimit ? StopReason.TimeLimit : StopReason.None;
    }

    private bool HeldOnTarget(double dt, in Reading reading)
    {
        bool onTarget = reading.Degrees <= FlightLimits.TurnDoneDegrees && reading.TurnSpeed <= FlightLimits.TurnDoneRate &&
                        ShipAccess.Velocity(Grid).Length() <= FlightLimits.StoppedSpeed;
        stillSeconds = onTarget ? stillSeconds + dt : 0;
        return stillSeconds >= HoldSeconds;
    }

    private void Sample(double dt, bool done, in Reading reading, Vector3 local)
    {
        logAge += dt;
        if (!done && logAge < LogInterval) return;
        logAge = 0;
        FlightLog.Sample($"{tag} {Name} t={Seconds:0.00} angleLeft={reading.Degrees:0.00} turnSpeed={reading.TurnSpeed:0.0000} " +
                         $"wantedLocal=({local.X:0.0000}, {local.Y:0.0000}, {local.Z:0.0000}) drift={reading.Drift:0.000}" +
                         SampleEnd());
    }
}
