using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>The way the drills look against gravity. Where the cockpit looks does not matter.</summary>
internal enum DrillSide { Front, Down, Up }

/// <summary>What the player says in the dialog about a miner's drills. Only these two can be flown.</summary>
internal enum DrillSetting { Front, Down }

/// <summary>The drill direction against gravity and the player's setting. Pure maths.</summary>
internal static class DrillSides
{
    /// <summary>Drills within 45 degrees of gravity count as down, within 45 degrees of the other way as up.</summary>
    private const float Cone = 0.7071f;

    /// <param name="drills">Where the drills look, a grid axis.</param>
    /// <param name="gravityDown">Gravity direction in grid axes; zero or tiny in space: everything is front.</param>
    public static DrillSide Of(Vector3 drills, Vector3 gravityDown)
    {
        if (!(gravityDown.Length() > 0)) return DrillSide.Front;
        float along = Vector3.Dot(drills, Vector3.Normalize(gravityDown));
        if (along >= Cone) return DrillSide.Down;
        return along <= -Cone ? DrillSide.Up : DrillSide.Front;
    }

    public static bool Fits(DrillSetting setting, DrillSide side) =>
        side == (setting == DrillSetting.Down ? DrillSide.Down : DrillSide.Front);
}
