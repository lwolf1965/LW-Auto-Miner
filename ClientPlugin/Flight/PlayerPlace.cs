using System;
using Keen.Game2.Simulation.GameSystems.Control;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>Where the player is: the character, or what he controls. Server update thread only. Read only.</summary>
internal static class PlayerPlace
{
    private static bool failed;

    /// <summary>Null when it cannot be told.</summary>
    public static Vector3D? Read(Session session)
    {
        try
        {
            IdentityId? identity = session.SessionComponents.Single<IdentitiesSessionComponent>()
                .TryGetDefaultPlayerIdentity();
            if (identity is not { } player) return null;
            Entity controlled = session.SessionComponents.Single<IPerPlayerData>()
                .GetPerPlayerData<ControlPerPlayerData>(player).LastControlledEntity;
            if (controlled == null || !controlled.Data.Has<WorldTransform>()) return null;
            return controlled.Data.Get<WorldTransform>().Position;
        }
        catch (Exception e)
        {
            if (!failed) FlightLog.Warn("PLAYER place cannot be read, the dialog lists all miners: " + e);
            failed = true;
            return null;
        }
    }
}
