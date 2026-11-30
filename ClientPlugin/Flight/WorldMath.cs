using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>
/// Where the game's two vector types meet: places in the world are double (<c>Vector3D</c>), directions and ways about
/// the size of a ship are float (<c>Vector3</c>). Pure.
/// </summary>
internal static class WorldMath
{
    /// <summary>The way from one world place to another that is near it.</summary>
    public static Vector3 Offset(Vector3D from, Vector3D to) => (Vector3)(to - from);

    /// <summary>The world place of a point given in the axes of something that stands at the pose.</summary>
    public static Vector3D ToWorld(this WorldTransform pose, Vector3 local) =>
        pose.Position + Vector3.Transform(local, pose.Orientation);

    /// <summary>The vector made longer or shorter by a factor that was worked out in double.</summary>
    public static Vector3 Times(this Vector3 vector, double factor) => vector * (float)factor;
}
