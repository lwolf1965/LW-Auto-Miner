using Keen.VRage.Core;
using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Turns the ship on the spot until the nose points at a position, the shortest way; roll stays as it comes.</summary>
internal sealed class TurnStep : SpotTurn
{
    private readonly Vector3 noseAxis;
    private readonly Vector3D target;
    private double leastDegrees = 180;

    public TurnStep(string tag, ShipInput input, Vector3 noseAxis, Vector3D target) : base(tag, input)
    {
        this.noseAxis = noseAxis;
        this.target = target;
    }

    protected override string Name => "TURN";

    protected override TurnError Measure(WorldTransform pose)
    {
        Vector3 nose = Vector3.Transform(noseAxis, pose.Orientation);
        Vector3 wanted = Vector3.Normalize(WorldMath.Offset(ShipAccess.BoxCentre(Grid), target));
        Vector3 cross = Vector3.Cross(nose, wanted);
        double radians = Math.Atan2(cross.Length(), Vector3.Dot(nose, wanted));
        // Right behind the nose there is no single shortest way: turn around a ship axis across the nose.
        Vector3 axis = cross.Length() > 0.001f
            ? Vector3.Normalize(cross)
            : Vector3.Transform(ShipAxes.SideAxes(noseAxis).A, pose.Orientation);
        return new TurnError(radians * 180 / Math.PI, radians, axis);
    }

    protected override double WrongWayFrom(double degrees, double startDegrees) =>
        leastDegrees = Math.Min(leastDegrees, degrees);

    protected override string DoneText(double startDegrees, double degreesLeft, double drift) =>
        $"start angle {startDegrees:0.0} deg, left {degreesLeft:0.00} deg, {Seconds:0.0} s, drift {drift:0.00} m";

    protected override string SampleEnd() => $" speed={ShipAccess.Velocity(Grid).Length():0.000}";
}
