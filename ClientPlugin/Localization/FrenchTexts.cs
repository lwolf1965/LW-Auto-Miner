using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "fr". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class FrenchTexts : UiTexts
{
    public override string Code => "fr";
    protected override NumberStyle Numbers => NumberStyle.Spaced;
    public override string Percent(double percent) => $"{Whole(percent)} %";

    public override string SettingsTitle => "Paramètres de LW Auto Miner";
    public override string SettingsMinCells => "Minimum de cellules de minerai (lignes et liste)";
    public override string SettingsSpacing => "Espacement des lignes, % de la zone de forage";
    public override string SettingsStopKey => "Touche « Tout arrêter »";

    public override string MinerColumn => "Mineur";
    public override string ResourcesColumn => "Ressources";
    public override string CargoColumn => "Cargaison";
    public override string OreColumn => "Minerai";
    public override string StartButton => "Démarrer";
    public override string DockButton => "Amarrer";
    public override string StopButton => "Arrêter";
    public override string DockAllButton => "Tout amarrer";
    public override string StopAllButton => "Tout arrêter";
    public override string CloseButton => "Fermer";
    public override string MinerSetupTitle => "Réglages du mineur";
    public override string SetupUsePlugin(int percent) => $"Utiliser le réglage du plugin ({Percent(percent)})";
    public override string ApplyButton => "Appliquer";
    public override string CancelButton => "Annuler";
    public override string SetupLocked => "Le mineur est en vol : les changements valent pour son prochain trajet.";
    public override string NoMiners => "Aucun mineur étiqueté trouvé";
    public override string OreUnreadable => "trop loin pour compter";
    public override string Battery(string charge) => $"Batterie {charge}";
    public override string Hydrogen(string level) => $"Hydrogène {level}";

    public override string InfoProblems => "Problèmes";
    public override string InfoNoAntenna => "Pas d’antenne";
    public override string InfoNoOreDetector => "Pas de détecteur de minerai";
    public override string InfoDrillDirectionUnclear => "Direction des foreuses incertaine";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Foreuses : vers le bas" : "Foreuses : vers l’avant";
    public override string InfoNoThrust(string directions) => $"Pas de poussée : {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Avant",
        ShipDirection.Back => "Arrière",
        ShipDirection.Left => "Gauche",
        ShipDirection.Right => "Droite",
        ShipDirection.Up => "Haut",
        _ => "Bas",
    };
    public override string InfoMassSection => "Masse et cargaison";
    public override string InfoShipMass => "Masse du vaisseau";
    public override string InfoFullMass => "Masse totale (vaisseau + limite de cargaison)";
    public override string InfoCargoLimit => "Limite de cargaison";
    public override string InfoStorage => "Stockage";
    public override string InfoThrustSection => "Poussée le long des foreuses";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Espace";
    public override string InfoSpaceNote => "Espace : cargaison maximale";
    public override string InfoGravityNote(string gravity) => $"{gravity} : masse totale tenue";
    public override string InfoWeakest => "la plus faible";
    public override string InfoEnginesSection => "Moteurs et énergie";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Propulseurs à hydrogène" : "Propulseurs électriques";
    public override string InfoGyroscopes => "Gyroscopes";
    public override string InfoBattery => "Batterie";
    public override string InfoHydrogen => "Hydrogène";
    public override string InfoOtherPower => "Autre énergie";
    public override string InfoNone => "aucun";
    public override string InfoPowerDraw => "Consommation";
    public override string InfoFlightPower => "Puissance de vol";
    public override string InfoMiningSection => "Extraction";
    public override string InfoDrills => "Foreuses";
    public override string InfoDrillArea => "Surface de forage";
    public override string InfoOreDetector => "Détecteur de minerai";
    public override string InfoLinkSection => "Liaison";
    public override string InfoAntenna => "Antenne";
    public override string InfoPresent => "présente";
    public override string InfoNotFound => "introuvable";
    public override string InfoRegistrationGrid => "Grid d'enregistrement";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} sur {Kilowatts(supply)}";

    public override string Ready => "Prêt";
    public override string MinerLost => "Perdu : aucun vol enregistré, ramenez-le au dock";
    public override string WaitsForPilot => "Attend le pilote : Dock le ramène à la base";
    public override string PilotInControl => "Pilote aux commandes";
    public override string UnloadWaiting => "Attend le déchargement";
    public override string Undocking => "Désamarrage";
    public override string Turning => "Rotation";
    public override string Braking => "Freinage";
    public override string Docking => "Amarrage";
    public override string UnloadWaitingBecause(string why) => $"Attend le déchargement : {why}";
    public override string Done => "Terminé, amarré";
    public override string DoneBecause(string why) => $"Terminé, amarré : {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "pas de roche au repère",
        DoneReason.NoOreReached => "aucun minerai trouvé, seulement de la roche",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Recherche du chemin du retour";
    public override string FindWayHomeNoSignal => "Recherche du chemin du retour : pas de signal";
    public override string FindWayHomeMotherMoving => "Recherche du chemin du retour : grid d'enregistrement en mouvement";
    public override string FindWayHomeBlocked => "Recherche du chemin du retour : chemin bloqué, attente";
    public override string Moving(double along, double length) => $"Déplacement {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Retour {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Attend {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"attend {minerName}, qui attend aussi";
    public override string Drilling(double depth, double length) => $"Forage {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Recul {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"coincé dans le minerai {Whole(depth)}/{Whole(length)} m" : $"coincé dans la roche {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Pas prêt : {why}";
    public override string Stopped(string why) => $"Arrêté : {why}";
    public override string ObstacleNamed(string name) => $"obstacle - {name}";
    public override string UnknownObject => "objet inconnu";
    public override string TerrainOrObject => "terrain ou objet";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"deux grilles avec le tag {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "plus d’un connecteur verrouillé",
        StartProblem.NotDockedOnMother => "non amarré au grid d'enregistrement",
        StartProblem.NoAntenna => "pas d’antenne",
        StartProblem.NoOreDetector => "pas de détecteur de minerai",
        StartProblem.NoAntennaLink => "pas de liaison d’antenne",
        StartProblem.SomeoneInCockpit => "quelqu’un dans le cockpit",
        StartProblem.SteeringModeActive => "pilotage à la souris actif",
        StartProblem.NoFlightControls => "pas de commandes de vol",
        StartProblem.NoWorkingGyro => "pas de gyroscope fonctionnel",
        StartProblem.ConnectorDirectionUnclear => "direction du connecteur incertaine",
        StartProblem.NoThrustAlongPath => "pas de poussée le long du trajet",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "pas de poussée vers l’avant",
            ShipDirection.Back => "pas de poussée vers l’arrière",
            ShipDirection.Left => "pas de poussée vers la gauche",
            ShipDirection.Right => "pas de poussée vers la droite",
            ShipDirection.Up => "pas de poussée vers le haut",
            _ => "pas de poussée vers le bas",
        },
        StartProblem.DrillDirectionUnclear => "direction des foreuses incertaine",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "foreuses orientées vers le bas",
            DrillSide.Up => "foreuses orientées vers le haut",
            _ => "foreuses orientées vers l’avant",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"puissance {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Remplissez d’abord les réservoirs d’hydrogène ({refusal.Hydrogen * 100:0} % sur {HydrogenRule.Minimum * 100:0} %)"),
        StartProblem.NoOreDetected => "aucun minerai détecté",
        StartProblem.OreTooSteep => "minerai trop incliné",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"arrêt d’urgence ({emergencyKey})",
        StopReason.StopButton => "bouton d’arrêt",
        StopReason.OffLine => "écart de la ligne",
        StopReason.Rotated => "vaisseau pivoté",
        StopReason.TooFast => "trop rapide",
        StopReason.WrongWay => "mauvaise direction",
        StopReason.MotherMoved => "grid d'enregistrement déplacé",
        StopReason.PilotInCockpit => "quelqu’un dans le cockpit",
        StopReason.TimeLimit => "limite de temps",
        StopReason.Obstacle => "obstacle",
        StopReason.DisconnectFailed => "échec du désamarrage",
        StopReason.ParkingBrakeOn => "frein de stationnement encore serré",
        StopReason.SteeringModeActive => "pilotage à la souris actif",
        StopReason.DampenersOff => "amortisseurs désactivés",
        StopReason.NoThrust => "pas de poussée",
        StopReason.GyroLost => "pas de gyroscope fonctionnel",
        StopReason.ShipLost => "vaisseau perdu",
        StopReason.WorldClosing => "le monde se ferme",
        StopReason.TurnFailed => "échec de la rotation",
        StopReason.BackOutBlocked => "recul bloqué",
        StopReason.DockingFailed => "échec de l’amarrage",
        StopReason.Stuck => "coincé",
        StopReason.Blocked => "bloqué, intervention du pilote requise",
        StopReason.NotMovingDocked => "immobile après le désamarrage, amarré",
        StopReason.NotMovingNotDocked => "immobile après le désamarrage, non amarré",
        StopReason.HomeNoPowerDocked => "pas d’énergie à la base, amarré",
        StopReason.HomeNoPowerNotDocked => "pas d’énergie à la base, non amarré",
        StopReason.CannotHoldDocked => "ne tient pas la position, amarré",
        StopReason.CannotHoldNotDocked => "ne tient pas la position, non amarré",
        StopReason.ThrustersDidNotStart => "propulseurs non démarrés, amarré",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "les mineurs s’attendent l’un l’autre",
        _ => "erreur (voir le journal)",
    };
}
