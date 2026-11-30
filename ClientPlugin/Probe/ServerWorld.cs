using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core.Game.Systems;

namespace ClientPlugin.Probe;

/// <summary>The game's server world, seen from a session that is being updated.</summary>
internal static class ServerWorld
{
    /// <summary>False when the update is not of the server world's session (client, menu).</summary>
    public static bool TryFind(Session session, out GameCoreScene scene, out WorldSessionComponent world)
    {
        scene = ProbeEngine.Host?.Scene?.UserObject as GameCoreScene;
        world = scene?.GameServer?.TryGet<WorldSessionComponent>();
        return world != null && ReferenceEquals(world.OwnedSession, session);
    }
}
