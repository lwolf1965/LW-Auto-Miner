using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "de". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class GermanTexts : UiTexts
{
    public override string Code => "de";
    protected override NumberStyle Numbers => NumberStyle.European;
    public override string Percent(double percent) => $"{Whole(percent)} %";

    public override string SettingsTitle => "LW Auto Miner – Einstellungen";
    public override string SettingsMinCells => "Mindestanzahl Erzzellen (Linien und Liste)";
    public override string SettingsSpacing => "Linienabstand, % der Bohrfläche";
    public override string SettingsStopKey => "Taste „Alle stoppen“";

    public override string MinerColumn => "Bergbauschiff";
    public override string ResourcesColumn => "Ressourcen";
    public override string CargoColumn => "Fracht";
    public override string OreColumn => "Erz";
    public override string StartButton => "Start";
    public override string DockButton => "Andocken";
    public override string StopButton => "Stopp";
    public override string DockAllButton => "Alle andocken";
    public override string StopAllButton => "Alle stoppen";
    public override string CloseButton => "Schließen";
    public override string MinerSetupTitle => "Miner-Einstellungen";
    public override string SetupUsePlugin(int percent) => $"Plugin-Einstellung verwenden ({Percent(percent)})";
    public override string ApplyButton => "Übernehmen";
    public override string CancelButton => "Abbrechen";
    public override string SetupLocked => "Das Schiff fliegt: Änderungen gelten für den nächsten Flug.";
    public override string NoMiners => "Keine Bergbauschiffe mit Tag gefunden";
    public override string OreUnreadable => "zu weit zum Zählen";
    public override string Battery(string charge) => $"Batterie {charge}";
    public override string Hydrogen(string level) => $"Wasserstoff {level}";

    public override string InfoProblems => "Probleme";
    public override string InfoNoAntenna => "Keine Antenne";
    public override string InfoNoOreDetector => "Kein Erzdetektor";
    public override string InfoDrillDirectionUnclear => "Bohrerrichtung unklar";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Bohrer: unten" : "Bohrer: vorn";
    public override string InfoNoThrust(string directions) => $"Kein Schub: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Vorn",
        ShipDirection.Back => "Hinten",
        ShipDirection.Left => "Links",
        ShipDirection.Right => "Rechts",
        ShipDirection.Up => "Oben",
        _ => "Unten",
    };
    public override string InfoMassSection => "Masse und Fracht";
    public override string InfoShipMass => "Schiffsmasse";
    public override string InfoFullMass => "Gesamtmasse (Schiff + Frachtlimit)";
    public override string InfoCargoLimit => "Frachtlimit";
    public override string InfoStorage => "Lager";
    public override string InfoThrustSection => "Schub entlang der Bohrer";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Weltraum";
    public override string InfoSpaceNote => "Weltraum: maximale Fracht";
    public override string InfoGravityNote(string gravity) => $"{gravity}: haltbare Gesamtmasse";
    public override string InfoWeakest => "schwächste";
    public override string InfoEnginesSection => "Triebwerke und Energie";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Triebwerke Wasserstoff" : "Triebwerke elektrisch";
    public override string InfoGyroscopes => "Gyroskope";
    public override string InfoBattery => "Batterie";
    public override string InfoHydrogen => "Wasserstoff";
    public override string InfoOtherPower => "Sonstige Energie";
    public override string InfoNone => "keine";
    public override string InfoPowerDraw => "Verbrauch";
    public override string InfoFlightPower => "Flugleistung";
    public override string InfoMiningSection => "Bergbau";
    public override string InfoDrills => "Bohrer";
    public override string InfoDrillArea => "Bohrfläche";
    public override string InfoOreDetector => "Erzdetektor";
    public override string InfoLinkSection => "Verbindung";
    public override string InfoAntenna => "Antenne";
    public override string InfoPresent => "vorhanden";
    public override string InfoNotFound => "nicht gefunden";
    public override string InfoRegistrationGrid => "Registrierungs-Grid";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} von {Kilowatts(supply)}";

    public override string Ready => "Bereit";
    public override string MinerLost => "Verloren: kein gespeicherter Flug, zum Dock fliegen";
    public override string WaitsForPilot => "Wartet auf den Piloten: Dock bringt es heim";
    public override string PilotInControl => "Pilot steuert";
    public override string UnloadWaiting => "Wartet auf Entladung";
    public override string Undocking => "Abdocken";
    public override string Turning => "Drehung";
    public override string Braking => "Bremsen";
    public override string Docking => "Andocken";
    public override string UnloadWaitingBecause(string why) => $"Wartet auf Entladung: {why}";
    public override string Done => "Fertig, angedockt";
    public override string DoneBecause(string why) => $"Fertig, angedockt: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "kein Gestein an der Markierung",
        DoneReason.NoOreReached => "kein Erz gefunden, nur Gestein",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Heimweg suchen";
    public override string FindWayHomeNoSignal => "Heimweg suchen: kein Signal";
    public override string FindWayHomeMotherMoving => "Heimweg suchen: Registrierungs-Grid bewegt sich";
    public override string FindWayHomeBlocked => "Heimweg suchen: Weg blockiert, warte";
    public override string Moving(double along, double length) => $"Bewegung {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Rückkehr {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Wartet auf {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"wartet auf {minerName}, der auch wartet";
    public override string Drilling(double depth, double length) => $"Bohren {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Rückwärts heraus {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"festgefahren im Erz {Whole(depth)}/{Whole(length)} m" : $"festgefahren im Gestein {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Nicht bereit: {why}";
    public override string Stopped(string why) => $"Gestoppt: {why}";
    public override string ObstacleNamed(string name) => $"Hindernis - {name}";
    public override string UnknownObject => "unbekanntes Objekt";
    public override string TerrainOrObject => "Gelände oder Objekt";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"zwei Grids mit Tag {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "mehr als ein Konnektor verriegelt",
        StartProblem.NotDockedOnMother => "nicht am Registrierungs-Grid angedockt",
        StartProblem.NoAntenna => "keine Antenne",
        StartProblem.NoOreDetector => "kein Erzdetektor",
        StartProblem.NoAntennaLink => "keine Antennenverbindung",
        StartProblem.SomeoneInCockpit => "jemand im Cockpit",
        StartProblem.SteeringModeActive => "Mausziel-Steuerung aktiv",
        StartProblem.NoFlightControls => "keine Flugsteuerung",
        StartProblem.NoWorkingGyro => "kein funktionierendes Gyroskop",
        StartProblem.ConnectorDirectionUnclear => "Konnektorrichtung unklar",
        StartProblem.NoThrustAlongPath => "kein Schub entlang des Weges",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "kein Schub nach vorn",
            ShipDirection.Back => "kein Schub nach hinten",
            ShipDirection.Left => "kein Schub nach links",
            ShipDirection.Right => "kein Schub nach rechts",
            ShipDirection.Up => "kein Schub nach oben",
            _ => "kein Schub nach unten",
        },
        StartProblem.DrillDirectionUnclear => "Bohrerrichtung unklar",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "Bohrer zeigen nach unten",
            DrillSide.Up => "Bohrer zeigen nach oben",
            _ => "Bohrer zeigen nach vorn",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"Leistung {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Zuerst die Wasserstofftanks füllen ({refusal.Hydrogen * 100:0} % von {HydrogenRule.Minimum * 100:0} %)"),
        StartProblem.NoOreDetected => "kein Erz erkannt",
        StartProblem.OreTooSteep => "Erz zu steil",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"Notstopp ({emergencyKey})",
        StopReason.StopButton => "Stopp-Taste",
        StopReason.OffLine => "von der Linie abgekommen",
        StopReason.Rotated => "Schiff gedreht",
        StopReason.TooFast => "zu schnell",
        StopReason.WrongWay => "falsche Richtung",
        StopReason.MotherMoved => "Registrierungs-Grid bewegt",
        StopReason.PilotInCockpit => "jemand im Cockpit",
        StopReason.TimeLimit => "Zeitlimit",
        StopReason.Obstacle => "Hindernis",
        StopReason.DisconnectFailed => "Abdocken fehlgeschlagen",
        StopReason.ParkingBrakeOn => "Feststellbremse noch an",
        StopReason.SteeringModeActive => "Mausziel-Steuerung aktiv",
        StopReason.DampenersOff => "Dämpfer aus",
        StopReason.NoThrust => "kein Schub",
        StopReason.GyroLost => "kein funktionierendes Gyroskop",
        StopReason.ShipLost => "Schiff verloren",
        StopReason.WorldClosing => "Welt wird geschlossen",
        StopReason.TurnFailed => "Drehung fehlgeschlagen",
        StopReason.BackOutBlocked => "Rückwärtsfahrt blockiert",
        StopReason.DockingFailed => "Andocken fehlgeschlagen",
        StopReason.Stuck => "festgefahren",
        StopReason.Blocked => "blockiert, Eingreifen des Piloten nötig",
        StopReason.NotMovingDocked => "bewegt sich nach dem Abdocken nicht, angedockt",
        StopReason.NotMovingNotDocked => "bewegt sich nach dem Abdocken nicht, nicht angedockt",
        StopReason.HomeNoPowerDocked => "Heimat ohne Strom, angedockt",
        StopReason.HomeNoPowerNotDocked => "Heimat ohne Strom, nicht angedockt",
        StopReason.CannotHoldDocked => "Position nicht haltbar, angedockt",
        StopReason.CannotHoldNotDocked => "Position nicht haltbar, nicht angedockt",
        StopReason.ThrustersDidNotStart => "Triebwerke nicht gestartet, angedockt",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "Bergbauschiffe warten aufeinander",
        _ => "Fehler (siehe Log)",
    };
}
