namespace ClientPlugin.Flight;

/// <summary>
/// What a leg does with the things the rays see that are no obstacle: the player (ignored) and loose items (a lower
/// speed until the ship is past them). One for each leg; <see cref="StraightLeg"/> and <see cref="TurningLeg"/> share it.
/// </summary>
internal sealed class LooseWatch
{
    private bool playerLogged;

    /// <summary>The distance along the leg up to which the speed is kept low, or null.</summary>
    public double? Until { get; private set; }

    /// <param name="announce">False when the leg is too slow for the lower speed to matter: no log line.</param>
    public void Note(string tag, in Sighting seen, double along, bool announce)
    {
        if (seen.Player is { } player && !playerLogged)
        {
            playerLogged = true;
            FlightLog.Info($"{tag} PLAYER seen {player:0.0} m ahead: ignored");
        }
        if (seen.Loose is not { } loose) return;
        double until = along + loose + MiningScenario.LoosePassMargin;
        if (Until is { } known && until <= known) return;
        if ((Until == null || along >= Until) && announce)
            FlightLog.Info($"{tag} LOOSE item {loose:0.0} m ahead: at most {MiningScenario.LoosePassSpeed:0} m/s past it");
        Until = until;
    }
}
