using System;
using Keen.VRage.Library.Mathematics;
using System.Collections.Generic;

namespace ClientPlugin.Flight;

/// <summary>
/// Log only, once a second at the rock: the room on the four sides from the rays and from the asteroid data (cells of
/// about 1 m, path 0.5 m wider than the ship, so it reads tighter). The flight uses only the rays.
/// </summary>
internal sealed class ClearanceLog
{
    private double age;
    private bool failed;

    public void Tick(FlightContext context, string state, double dt)
    {
        age += dt;
        if (failed || age < MiningScenario.RoomLogInterval || context.Drill == null) return;
        age = 0;
        try
        {
            Vector3 nose = context.Plan.Nose;
            IReadOnlyList<SideRoom> room = ClearanceProbe.Look(context.Session, context.Grid, nose);
            Quaternion orientation = ShipAccess.GridTransform(context.Grid).Orientation;
            RockInPath path = context.RockInDrillPath();
            string data = "";
            foreach (SideRoom side in room)
            {
                (bool known, double? metres) = path.InData(side.Axis, Vector3.Transform(side.Axis, orientation),
                    orientation, MiningScenario.ClearanceRange);
                data += $" {side.Name}={(known ? metres?.ToString("0.00") ?? "clear" : "unknown")}";
            }
            FlightLog.Sample($"{context.Tag} ROOMNOW state={state} depth={context.Drill.Depth:0.000} rays: " +
                             $"{ClearanceRules.Describe(room)}; data:{data}; {context.Drill.DescribeDrift()}");
        }
        catch (Exception e)
        {
            failed = true;
            FlightLog.Warn($"{context.Tag} ROOMNOW switched off: {e}");
        }
    }
}
