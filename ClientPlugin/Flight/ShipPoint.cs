using System.Collections.Generic;
using System.Linq;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// The point that stands for the whole ship in flight: the drill line runs through it. Across the nose axis it is the
/// middle of the drill cuts, along that axis it is level with the middle of the ship box. All in grid axes. Pure maths.
/// </summary>
internal static class ShipPoint
{
    public static Vector3 Of(Vector3 boxCentre, IReadOnlyCollection<Vector3> cutCentres, Vector3 noseAxis)
    {
        Vector3 low = cutCentres.Aggregate(Vector3.Min);
        Vector3 high = cutCentres.Aggregate(Vector3.Max);
        Vector3 middle = (low + high) * 0.5f;
        return middle + noseAxis * Vector3.Dot(boxCentre - middle, noseAxis);
    }
}
