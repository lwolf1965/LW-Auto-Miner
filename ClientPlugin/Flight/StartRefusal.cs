namespace ClientPlugin.Flight;

internal enum StartProblem
{
    TwoGridsWithTag, NoMotherTag, SeveralConnectorsLocked, NotDockedOnMother, NoAntennaLink,
    SomeoneInCockpit, SteeringModeActive, NoFlightControls, NoWorkingGyro, ConnectorDirectionUnclear,
    NoThrustAlongPath, MissingThrust, DrillDirectionUnclear, NoOreDetected,
    /// <summary>The way to the picked ore is steeper than the full ship can fly (<see cref="SteepRule"/>).</summary>
    OreTooSteep,
    /// <summary>More cargo than the safe maximum: shown as waiting to be unloaded, not as "not ready".</summary>
    CargoOverMaximum
}

/// <param name="Missing">For <see cref="StartProblem.MissingThrust"/>: the first direction without thrust.</param>
/// <param name="Tag">For <see cref="StartProblem.TwoGridsWithTag"/>: the miner tag two grids have.</param>
internal readonly record struct StartRefusal(StartProblem Problem, ShipDirection? Missing = null, string Tag = null);
