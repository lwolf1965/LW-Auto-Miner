using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>The corners of a way via free space: out of the rock, across, then in to the target.</summary>
/// <param name="Back">How far back out along the line, in m.</param>
/// <param name="Retreat">Where the ship is after backing out.</param>
/// <param name="Across">Where the ship is after the move across; from there it goes straight in to the target.</param>
internal sealed record ViaPlan(double Back, Vector3D Retreat, Vector3D Across);

/// <summary>
/// The lines of one deposit run side by side, and the ship stands at the rock where they start: a straight move across
/// to another line start often has rock in the way. This looks for the shortest way back out along the line where the
/// move across is clear (the asteroid data in the swept box), then the move in again. Read only.
/// </summary>
internal static class ViaRoute
{
    /// <param name="target">Where the ship is to be, as a ship position (like the start of a line).</param>
    /// <param name="line">The drill line, a unit vector; backing out goes against it.</param>
    /// <returns>Null when there is no such way up to the longest distance.</returns>
    public static ViaPlan Find(FlightContext context, Vector3D target, Vector3 line, string label)
    {
        Vector3D here = ShipAccess.ShipTransform(context.Grid).Position;
        Vector3D centre = ShipAccess.BoxCentre(context.Grid);
        Vector3 across = WorldMath.Offset(here, target);
        IEnumerable<VoxelStorageComponentBase> bodies = context.Drill.Bodies.Found;

        bool BackClear(double back)
        {
            Vector3 way = line.Times(-back);
            RockPathReport rock = RockPath.Check(context, bodies, way, centre);
            Sighting seen = new ObstacleCheck(context.Session, context.Grid, new[] { context.Grid })
                .Find(PlaceMove.AxisFor(context, way), Vector3.Normalize(way), back);
            return rock.Clear && seen.InTheWay == null;
        }

        bool AcrossClear(double back) =>
            RockPath.Check(context, bodies, across, centre + (Vector3D)line.Times(-back)).Clear;

        bool InClear(double back) =>
            RockPath.Check(context, bodies, line.Times(back), centre + (Vector3D)(across - line.Times(back))).Clear;

        double? found = ViaChoice.Shortest(MiningScenario.ViaBacks, BackClear, AcrossClear, InClear);
        if (found is not { } distance)
        {
            FlightLog.Info($"{context.Tag} VIA to {label}: no way out of the rock and across within " +
                           $"{MiningScenario.ViaBacks[^1]:0} m");
            return null;
        }
        Vector3 retreat = line.Times(-distance);
        FlightLog.Info($"{context.Tag} VIA to {label}: back {distance:0} m along the line, across {across.Length():0.0} m, " +
                       "then in again");
        return new ViaPlan(distance, here + (Vector3D)retreat, here + (Vector3D)(retreat + across));
    }
}
