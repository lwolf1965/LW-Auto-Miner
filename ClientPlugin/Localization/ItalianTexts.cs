using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "it". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class ItalianTexts : UiTexts
{
    public override string Code => "it";
    protected override NumberStyle Numbers => NumberStyle.European;

    public override string SettingsTitle => "Impostazioni di LW Auto Miner";
    public override string SettingsMinCells => "Celle di minerale minime (linee ed elenco)";
    public override string SettingsSpacing => "Spaziatura delle linee, % dell’area delle trivelle";
    public override string SettingsStopKey => "Tasto «Ferma tutto»";

    public override string MinerColumn => "Minatore";
    public override string ResourcesColumn => "Risorse";
    public override string CargoColumn => "Carico";
    public override string OreColumn => "Minerale";
    public override string StartButton => "Avvia";
    public override string DockButton => "Attracca";
    public override string StopButton => "Ferma";
    public override string DockAllButton => "Attracca tutti";
    public override string StopAllButton => "Ferma tutti";
    public override string CloseButton => "Chiudi";
    public override string MinerSetupTitle => "Impostazioni del minatore";
    public override string SetupUsePlugin(int percent) => $"Usa l’impostazione del plugin ({Percent(percent)})";
    public override string ApplyButton => "Applica";
    public override string CancelButton => "Annulla";
    public override string SetupLocked => "Il minatore è in volo: le modifiche valgono per il prossimo viaggio.";
    public override string NoMiners => "Nessun minatore con tag trovato";
    public override string OreUnreadable => "troppo lontano per contare";
    public override string Battery(string charge) => $"Batteria {charge}";
    public override string Hydrogen(string level) => $"Idrogeno {level}";

    public override string InfoProblems => "Problemi";
    public override string InfoNoAntenna => "Nessuna antenna";
    public override string InfoNoOreDetector => "Nessun rilevatore di minerale";
    public override string InfoDrillDirectionUnclear => "Direzione delle trivelle poco chiara";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Trivelle: giù" : "Trivelle: avanti";
    public override string InfoNoThrust(string directions) => $"Nessuna spinta: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Avanti",
        ShipDirection.Back => "Indietro",
        ShipDirection.Left => "Sinistra",
        ShipDirection.Right => "Destra",
        ShipDirection.Up => "Su",
        _ => "Giù",
    };
    public override string InfoMassSection => "Massa e carico";
    public override string InfoShipMass => "Massa della nave";
    public override string InfoFullMass => "Massa totale (nave + limite di carico)";
    public override string InfoCargoLimit => "Limite di carico";
    public override string InfoStorage => "Deposito";
    public override string InfoThrustSection => "Spinta lungo le trivelle";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Spazio";
    public override string InfoSpaceNote => "Spazio: carico massimo";
    public override string InfoGravityNote(string gravity) => $"{gravity}: massa totale sostenuta";
    public override string InfoWeakest => "la più debole";
    public override string InfoEnginesSection => "Motori ed energia";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Propulsori a idrogeno" : "Propulsori elettrici";
    public override string InfoGyroscopes => "Giroscopi";
    public override string InfoBattery => "Batteria";
    public override string InfoHydrogen => "Idrogeno";
    public override string InfoOtherPower => "Altra energia";
    public override string InfoNone => "nessuno";
    public override string InfoPowerDraw => "Consumo";
    public override string InfoFlightPower => "Potenza di volo";
    public override string InfoMiningSection => "Estrazione";
    public override string InfoDrills => "Trivelle";
    public override string InfoDrillArea => "Area delle trivelle";
    public override string InfoOreDetector => "Rilevatore di minerale";
    public override string InfoLinkSection => "Collegamento";
    public override string InfoAntenna => "Antenna";
    public override string InfoPresent => "presente";
    public override string InfoNotFound => "non trovata";
    public override string InfoRegistrationGrid => "Grid di registrazione";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} su {Kilowatts(supply)}";

    public override string Ready => "Pronto";
    public override string MinerLost => "Perso: nessun volo salvato, portalo al dock";
    public override string WaitsForPilot => "Attende il pilota: Dock lo riporta alla base";
    public override string PilotInControl => "Pilota ai comandi";
    public override string UnloadWaiting => "In attesa dello scarico";
    public override string Undocking => "Distacco";
    public override string Turning => "Rotazione";
    public override string Braking => "Frenata";
    public override string Docking => "Attracco";
    public override string UnloadWaitingBecause(string why) => $"In attesa dello scarico: {why}";
    public override string Done => "Fatto, attraccato";
    public override string DoneBecause(string why) => $"Fatto, attraccato: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "nessuna roccia al marcatore",
        DoneReason.NoOreReached => "nessun minerale trovato, solo roccia",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Ricerca della via di casa";
    public override string FindWayHomeNoSignal => "Ricerca della via di casa: nessun segnale";
    public override string FindWayHomeMotherMoving => "Ricerca della via di casa: il grid di registrazione si muove";
    public override string FindWayHomeBlocked => "Ricerca della via di casa: via bloccata, in attesa";
    public override string Moving(double along, double length) => $"Spostamento {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Ritorno {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Attende {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"attende {minerName}, che attende a sua volta";
    public override string Drilling(double depth, double length) => $"Perforazione {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Retromarcia {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"bloccato nel minerale {Whole(depth)}/{Whole(length)} m" : $"bloccato nella roccia {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Non pronto: {why}";
    public override string Stopped(string why) => $"Fermato: {why}";
    public override string ObstacleNamed(string name) => $"ostacolo - {name}";
    public override string UnknownObject => "oggetto sconosciuto";
    public override string TerrainOrObject => "terreno o oggetto";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"due strutture con il tag {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "più di un connettore bloccato",
        StartProblem.NotDockedOnMother => "non attraccato al grid di registrazione",
        StartProblem.NoAntenna => "nessuna antenna",
        StartProblem.NoOreDetector => "nessun rilevatore di minerale",
        StartProblem.NoAntennaLink => "nessun collegamento d’antenna",
        StartProblem.SomeoneInCockpit => "qualcuno nella cabina",
        StartProblem.SteeringModeActive => "guida con il mouse attiva",
        StartProblem.NoFlightControls => "nessun comando di volo",
        StartProblem.NoWorkingGyro => "nessun giroscopio funzionante",
        StartProblem.ConnectorDirectionUnclear => "direzione del connettore poco chiara",
        StartProblem.NoThrustAlongPath => "nessuna spinta lungo il percorso",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "nessuna spinta in avanti",
            ShipDirection.Back => "nessuna spinta indietro",
            ShipDirection.Left => "nessuna spinta a sinistra",
            ShipDirection.Right => "nessuna spinta a destra",
            ShipDirection.Up => "nessuna spinta in alto",
            _ => "nessuna spinta in basso",
        },
        StartProblem.DrillDirectionUnclear => "direzione delle trivelle poco chiara",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "le trivelle puntano in basso",
            DrillSide.Up => "le trivelle puntano in alto",
            _ => "le trivelle puntano in avanti",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"potenza {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Riempi prima i serbatoi di idrogeno ({refusal.Hydrogen * 100:0}% di {HydrogenRule.Minimum * 100:0}%)"),
        StartProblem.NoOreDetected => "nessun minerale rilevato",
        StartProblem.OreTooSteep => "minerale troppo ripido",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"arresto di emergenza ({emergencyKey})",
        StopReason.StopButton => "pulsante di arresto",
        StopReason.OffLine => "fuori dalla linea",
        StopReason.Rotated => "nave ruotata",
        StopReason.TooFast => "troppo veloce",
        StopReason.WrongWay => "direzione sbagliata",
        StopReason.MotherMoved => "il grid di registrazione si è spostato",
        StopReason.PilotInCockpit => "qualcuno nella cabina",
        StopReason.TimeLimit => "limite di tempo",
        StopReason.Obstacle => "ostacolo",
        StopReason.DisconnectFailed => "distacco non riuscito",
        StopReason.ParkingBrakeOn => "freno di stazionamento ancora inserito",
        StopReason.SteeringModeActive => "guida con il mouse attiva",
        StopReason.DampenersOff => "smorzatori spenti",
        StopReason.NoThrust => "nessuna spinta",
        StopReason.GyroLost => "nessun giroscopio funzionante",
        StopReason.ShipLost => "nave persa",
        StopReason.WorldClosing => "il mondo si sta chiudendo",
        StopReason.TurnFailed => "rotazione non riuscita",
        StopReason.BackOutBlocked => "retromarcia bloccata",
        StopReason.DockingFailed => "attracco non riuscito",
        StopReason.Stuck => "bloccato",
        StopReason.Blocked => "bloccato, serve l'intervento del pilota",
        StopReason.NotMovingDocked => "fermo dopo il distacco, attraccato",
        StopReason.NotMovingNotDocked => "fermo dopo il distacco, non attraccato",
        StopReason.HomeNoPowerDocked => "la base non ha energia, attraccato",
        StopReason.HomeNoPowerNotDocked => "la base non ha energia, non attraccato",
        StopReason.CannotHoldDocked => "non mantiene la posizione, attraccato",
        StopReason.CannotHoldNotDocked => "non mantiene la posizione, non attraccato",
        StopReason.ThrustersDidNotStart => "propulsori non avviati, attraccato",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "i minatori si aspettano a vicenda",
        _ => "errore (vedi log)",
    };
}
