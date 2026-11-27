namespace ClientPlugin.Flight;

internal enum StartProblem
{
    OnlyFirstMiner, TwoGridsWithTag, NoMotherTag, SeveralMothers, SeveralConnectorsLocked, NotDockedOnMother,
    SomeoneInCockpit, SteeringModeActive, NoFlightControls, NoWorkingGyro, ConnectorDirectionUnclear,
    NoThrustAlongPath, MissingThrust, DrillDirectionUnclear, NoOreDetected,
    /// <summary>More cargo than the safe maximum: shown as waiting to be unloaded, not as "not ready".</summary>
    CargoOverMaximum
}

/// <param name="Missing">For <see cref="StartProblem.MissingThrust"/>: the first direction without thrust.</param>
internal readonly record struct StartRefusal(StartProblem Problem, ShipDirection? Missing = null);
