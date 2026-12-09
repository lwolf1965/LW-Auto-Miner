using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace ClientPlugin.Probe;

/// <summary>
/// Whose ships the plugin may fly. On a world the player hosts, the plugin runs as the server and could fly, drill and
/// dock the grids of guests that carry a tag in a name (PR review 9 Dec). It acts for the local player only: the block
/// or, without an owner, its grid belongs to him. Same rule as LW Cargo Manager.
/// </summary>
internal static class AccessCheck
{
    /// <summary>The local player's identity; false while it is not known (the world is still loading).</summary>
    public static bool TryLocalPlayer(out IdentityId me)
    {
        me = default;
        GameCoreScene scene = ProbeEngine.Host?.Scene?.UserObject as GameCoreScene;
        WorldSessionComponent client = scene?.GameClient?.TryGet<WorldSessionComponent>();
        ClientPlayersSessionComponent players = client?.OwnedSession?.SessionComponents?.TryGet<ClientPlayersSessionComponent>();
        if (players == null || !players.LocalPlayerIdentity.IsValid()) return false;
        me = players.LocalPlayerIdentity;
        return true;
    }

    public static bool CanUse(Entity block, CubeGridComponent grid, IdentityId me)
    {
        IdentityId? owner = block.TryGetOwner() ?? grid?.Entity.TryGetOwner();
        return owner.HasValue && owner.Value.Equals(me);
    }
}
