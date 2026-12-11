using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "pl". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class PolishTexts : UiTexts
{
    public override string Code => "pl";
    protected override NumberStyle Numbers => NumberStyle.Spaced;

    public override string SettingsTitle => "Ustawienia LW Auto Miner";
    public override string SettingsMinCells => "Minimum komórek rudy (linie i lista)";
    public override string SettingsSpacing => "Odstęp linii, % powierzchni wierteł";
    public override string SettingsStopKey => "Klawisz „Zatrzymaj wszystko”";

    public override string MinerColumn => "Górnik";
    public override string ResourcesColumn => "Zasoby";
    public override string CargoColumn => "Ładunek";
    public override string OreColumn => "Ruda";
    public override string StartButton => "Start";
    public override string DockButton => "Dokuj";
    public override string StopButton => "Stop";
    public override string DockAllButton => "Dokuj wszystkie";
    public override string StopAllButton => "Zatrzymaj wszystkie";
    public override string CloseButton => "Zamknij";
    public override string MinerSetupTitle => "Ustawienia górnika";
    public override string SetupUsePlugin(int percent) => $"Użyj ustawienia wtyczki ({Percent(percent)})";
    public override string ApplyButton => "Zastosuj";
    public override string CancelButton => "Anuluj";
    public override string SetupLocked => "Górnik leci: zmiany obowiązują w jego następnej podróży.";
    public override string NoMiners => "Nie znaleziono górników z tagiem";
    public override string OreUnreadable => "za daleko do zliczenia";
    public override string Battery(string charge) => $"Bateria {charge}";
    public override string Hydrogen(string level) => $"Wodór {level}";

    public override string InfoProblems => "Problemy";
    public override string InfoNoAntenna => "Brak anteny";
    public override string InfoNoOreDetector => "Brak detektora rudy";
    public override string InfoDrillDirectionUnclear => "Kierunek wierteł niejasny";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Wiertła: dół" : "Wiertła: przód";
    public override string InfoNoThrust(string directions) => $"Brak ciągu: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Przód",
        ShipDirection.Back => "Tył",
        ShipDirection.Left => "Lewo",
        ShipDirection.Right => "Prawo",
        ShipDirection.Up => "Góra",
        _ => "Dół",
    };
    public override string InfoMassSection => "Masa i ładunek";
    public override string InfoShipMass => "Masa statku";
    public override string InfoFullMass => "Masa całkowita (statek + limit ładunku)";
    public override string InfoCargoLimit => "Limit ładunku";
    public override string InfoStorage => "Magazyn";
    public override string InfoThrustSection => "Ciąg wzdłuż wierteł";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Kosmos";
    public override string InfoSpaceNote => "Kosmos: maksymalny ładunek";
    public override string InfoGravityNote(string gravity) => $"{gravity}: utrzymywana masa całkowita";
    public override string InfoWeakest => "najsłabszy";
    public override string InfoEnginesSection => "Silniki i zasilanie";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Silniki wodorowe" : "Silniki elektryczne";
    public override string InfoGyroscopes => "Żyroskopy";
    public override string InfoBattery => "Bateria";
    public override string InfoHydrogen => "Wodór";
    public override string InfoOtherPower => "Inne zasilanie";
    public override string InfoNone => "brak";
    public override string InfoPowerDraw => "Pobór mocy";
    public override string InfoFlightPower => "Moc do lotu";
    public override string InfoMiningSection => "Wydobycie";
    public override string InfoDrills => "Wiertła";
    public override string InfoDrillArea => "Powierzchnia wierteł";
    public override string InfoOreDetector => "Detektor rudy";
    public override string InfoLinkSection => "Łączność";
    public override string InfoAntenna => "Antena";
    public override string InfoPresent => "jest";
    public override string InfoNotFound => "nie znaleziono";
    public override string InfoRegistrationGrid => "Grid rejestracji";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} z {Kilowatts(supply)}";

    public override string Ready => "Gotowy";
    public override string MinerLost => "Zagubiony: brak zapisanego lotu, doprowadź go do doku";
    public override string WaitsForPilot => "Czeka na pilota: Dock sprowadzi go do domu";
    public override string PilotInControl => "Pilot steruje";
    public override string UnloadWaiting => "Czeka na rozładunek";
    public override string Undocking => "Odłączanie";
    public override string Turning => "Obrót";
    public override string Braking => "Hamowanie";
    public override string Docking => "Dokowanie";
    public override string UnloadWaitingBecause(string why) => $"Czeka na rozładunek: {why}";
    public override string Done => "Gotowe, zadokowany";
    public override string DoneBecause(string why) => $"Gotowe, zadokowany: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "brak skały w znaczniku",
        DoneReason.NoOreReached => "nie znaleziono rudy, tylko skała",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Szukanie drogi do domu";
    public override string FindWayHomeNoSignal => "Szukanie drogi do domu: brak sygnału";
    public override string FindWayHomeMotherMoving => "Szukanie drogi do domu: grid rejestracji się porusza";
    public override string FindWayHomeBlocked => "Szukanie drogi do domu: droga zablokowana, czekanie";
    public override string Moving(double along, double length) => $"Ruch {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Powrót {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Czeka na {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"czeka na {minerName}, który też czeka";
    public override string Drilling(double depth, double length) => $"Wiercenie {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Cofanie {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"utknął w rudzie {Whole(depth)}/{Whole(length)} m" : $"utknął w skale {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Niegotowy: {why}";
    public override string Stopped(string why) => $"Zatrzymany: {why}";
    public override string ObstacleNamed(string name) => $"przeszkoda - {name}";
    public override string UnknownObject => "nieznany obiekt";
    public override string TerrainOrObject => "teren lub obiekt";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"dwie konstrukcje z tagiem {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "zablokowany więcej niż jeden łącznik",
        StartProblem.NotDockedOnMother => "niezadokowany do gridu rejestracji",
        StartProblem.NoAntenna => "brak anteny",
        StartProblem.NoOreDetector => "brak detektora rudy",
        StartProblem.NoAntennaLink => "brak łączności antenowej",
        StartProblem.SomeoneInCockpit => "ktoś jest w kokpicie",
        StartProblem.SteeringModeActive => "aktywne sterowanie myszą",
        StartProblem.NoFlightControls => "brak sterowania lotem",
        StartProblem.NoWorkingGyro => "brak sprawnego żyroskopu",
        StartProblem.ConnectorDirectionUnclear => "kierunek łącznika niejasny",
        StartProblem.NoThrustAlongPath => "brak ciągu wzdłuż trasy",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "brak ciągu do przodu",
            ShipDirection.Back => "brak ciągu do tyłu",
            ShipDirection.Left => "brak ciągu w lewo",
            ShipDirection.Right => "brak ciągu w prawo",
            ShipDirection.Up => "brak ciągu w górę",
            _ => "brak ciągu w dół",
        },
        StartProblem.DrillDirectionUnclear => "kierunek wierteł niejasny",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "wiertła skierowane w dół",
            DrillSide.Up => "wiertła skierowane w górę",
            _ => "wiertła skierowane do przodu",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"moc {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Najpierw napełnij zbiorniki wodoru ({refusal.Hydrogen * 100:0}% z {HydrogenRule.Minimum * 100:0}%)"),
        StartProblem.NoOreDetected => "nie wykryto rudy",
        StartProblem.OreTooSteep => "ruda zbyt stroma",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"zatrzymanie awaryjne ({emergencyKey})",
        StopReason.StopButton => "przycisk stop",
        StopReason.OffLine => "zjazd z linii",
        StopReason.Rotated => "statek obrócony",
        StopReason.TooFast => "za szybko",
        StopReason.WrongWay => "zły kierunek",
        StopReason.MotherMoved => "grid rejestracji się przesunął",
        StopReason.PilotInCockpit => "ktoś jest w kokpicie",
        StopReason.TimeLimit => "limit czasu",
        StopReason.Obstacle => "przeszkoda",
        StopReason.DisconnectFailed => "odłączenie nieudane",
        StopReason.ParkingBrakeOn => "hamulec postojowy nadal włączony",
        StopReason.SteeringModeActive => "aktywne sterowanie myszą",
        StopReason.DampenersOff => "tłumiki wyłączone",
        StopReason.NoThrust => "brak ciągu",
        StopReason.GyroLost => "brak sprawnego żyroskopu",
        StopReason.ShipLost => "statek utracony",
        StopReason.WorldClosing => "świat się zamyka",
        StopReason.TurnFailed => "obrót nieudany",
        StopReason.BackOutBlocked => "cofanie zablokowane",
        StopReason.DockingFailed => "dokowanie nieudane",
        StopReason.Stuck => "utknął",
        StopReason.Blocked => "zablokowany, wymagana interwencja pilota",
        StopReason.NotMovingDocked => "nie rusza po odłączeniu, zadokowany",
        StopReason.NotMovingNotDocked => "nie rusza po odłączeniu, niezadokowany",
        StopReason.HomeNoPowerDocked => "baza bez zasilania, zadokowany",
        StopReason.HomeNoPowerNotDocked => "baza bez zasilania, niezadokowany",
        StopReason.CannotHoldDocked => "nie utrzymuje pozycji, zadokowany",
        StopReason.CannotHoldNotDocked => "nie utrzymuje pozycji, niezadokowany",
        StopReason.ThrustersDidNotStart => "silniki nie wystartowały, zadokowany",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "górnicy czekają na siebie nawzajem",
        _ => "błąd (zobacz log)",
    };
}
