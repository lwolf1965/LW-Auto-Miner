using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>The way the drills look, as seen from the cockpit seat.</summary>
internal enum DrillSide { Front, Down, Up, Left, Right, Back }

/// <summary>What the player says in the dialog about a miner's drills. Only these two can be flown.</summary>
internal enum DrillSetting { Front, Down }

/// <summary>The drill direction against the cockpit and the player's setting. Pure maths.</summary>
internal static class DrillSides
{
    /// <param name="drills">Where the drills look; all three are grid axes.</param>
    /// <param name="front">Where the cockpit looks.</param>
    /// <param name="up">The cockpit's up.</param>
    public static DrillSide Of(Vector3 drills, Vector3 front, Vector3 up)
    {
        float ahead = Vector3.Dot(drills, front);
        float above = Vector3.Dot(drills, up);
        float right = Vector3.Dot(drills, Vector3.Cross(front, up));
        if (Math.Abs(ahead) >= Math.Abs(above) && Math.Abs(ahead) >= Math.Abs(right))
            return ahead > 0 ? DrillSide.Front : DrillSide.Back;
        if (Math.Abs(above) >= Math.Abs(right)) return above > 0 ? DrillSide.Up : DrillSide.Down;
        return right > 0 ? DrillSide.Right : DrillSide.Left;
    }

    public static bool Fits(DrillSetting setting, DrillSide side) =>
        side == (setting == DrillSetting.Down ? DrillSide.Down : DrillSide.Front);
}
