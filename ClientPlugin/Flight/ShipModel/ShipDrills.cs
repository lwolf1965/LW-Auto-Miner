using ClientPlugin.Probe;
using Keen.VRage.Core;
using System.Collections.Generic;
using ClientPlugin.Record;
using Keen.Game2.Simulation.WorldObjects.Tools.Voxels;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>One drill's cut ball. <c>Local</c>: from the ship's position to the cut centre, in ship axes.</summary>
internal readonly record struct DrillBall(Vector3 Local, double Radius);

/// <summary>The drills of a ship and their cuts, read from the game when asked.</summary>
internal sealed class ShipDrills
{
    private readonly Ship ship;

    public ShipDrills(Ship ship) => this.ship = ship;

    /// <summary>Null: no drill, or a cut that is not a ball.</summary>
    public IReadOnlyList<DrillBall> Balls(DrillMode mode)
    {
        WorldTransform pose = ShipAccess.ShipTransform(ship.Info.Grid);
        Quaternion toShip = Quaternion.Inverse(pose.Orientation);
        List<DrillBall> balls = new();
        foreach (DrillCut cut in DrillAccess.Cuts(ship.Info, mode == DrillMode.Collect))
        {
            if (cut.Radius is not { } radius) return null;
            balls.Add(new DrillBall(Vector3.Transform(WorldMath.Offset(pose.Position, cut.Transform.Position), toShip),
                radius));
        }
        return balls.Count > 0 ? balls : null;
    }
}
