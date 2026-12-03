namespace ClientPlugin.Flight;

internal enum StartProblem
{
    TwoGridsWithTag, NoMotherTag, SeveralConnectorsLocked, NotDockedOnMother,
    /// <summary>The miner has no working antenna or no working ore detector of its own.</summary>
    NoAntenna, NoOreDetector, NoAntennaLink,
    SomeoneInCockpit, SteeringModeActive, NoFlightControls, NoWorkingGyro, ConnectorDirectionUnclear,
    NoThrustAlongPath, MissingThrust, DrillDirectionUnclear,
    /// <summary>The drills do not look the way the miner's drill setting says.</summary>
    DrillsPointOtherWay,
    /// <summary>The miner's own power is less than it needs to fly (<see cref="FlightPower"/>).</summary>
    LowPower,
    /// <summary>The miner has hydrogen tanks and they are less full than <see cref="HydrogenRule.Minimum"/>.</summary>
    LowHydrogen,
    NoOreDetected,
    /// <summary>The way to the picked ore is steeper than the full ship can fly (<see cref="SteepRule"/>).</summary>
    OreTooSteep,
    /// <summary>More cargo than the safe maximum: shown as waiting to be unloaded, not as "not ready".</summary>
    CargoOverMaximum
}

/// <param name="Missing">For <see cref="StartProblem.MissingThrust"/>: the first direction without thrust.</param>
/// <param name="Tag">For <see cref="StartProblem.TwoGridsWithTag"/>: the miner tag two grids have.</param>
/// <param name="Drills">For <see cref="StartProblem.DrillsPointOtherWay"/>: where they look, from the cockpit.</param>
/// <param name="Power">For <see cref="StartProblem.LowPower"/>.</param>
/// <param name="Hydrogen">For <see cref="StartProblem.LowHydrogen"/>: the tanks' fill, from 0 to 1.</param>
internal readonly record struct StartRefusal(StartProblem Problem, ShipDirection? Missing = null, string Tag = null,
    DrillSide? Drills = null, FlightPower? Power = null, double? Hydrogen = null);

/// <summary>A miner with hydrogen tanks does not start with them nearly empty (Lone 3 Dec). No tanks: no check.</summary>
internal static class HydrogenRule
{
    public const double Minimum = 0.30;

    /// <param name="share">The tanks' fill from 0 to 1; null when the ship has no hydrogen tanks.</param>
    public static bool Enough(double? share) => share is not { } fill || fill >= Minimum;
}
