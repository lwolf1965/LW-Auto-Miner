using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Turns the ship on the spot back to a saved orientation, roll included.</summary>
internal sealed class AlignStep : SpotTurn
{
    private readonly Quaternion wanted;

    public AlignStep(string tag, ShipInput input, Quaternion wanted) : base(tag, input) => this.wanted = wanted;

    protected override string Name => "ALIGN";

    protected override TurnError Measure(WorldTransform pose)
    {
        (Vector3 axis, double radians) = Attitude.Error(pose.Orientation, wanted);
        return new TurnError(ShipAccess.AngleDegrees(pose.Orientation, wanted), radians, axis);
    }

    protected override double WrongWayFrom(double degrees, double startDegrees) => startDegrees;

    protected override string DoneText(double startDegrees, double degreesLeft, double drift) =>
        $"start angle {startDegrees:0.00} deg, left {degreesLeft:0.00} deg, {Seconds:0.0} s, drift {drift:0.000} m";
}
