using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "cs". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class CzechTexts : UiTexts
{
    public override string Code => "cs";
    protected override NumberStyle Numbers => NumberStyle.Spaced;
    public override string Percent(double percent) => $"{Whole(percent)} %";

    public override string SettingsTitle => "Nastavení LW Auto Miner";
    public override string SettingsMinCells => "Minimum buněk rudy (linie a seznam)";
    public override string SettingsSpacing => "Rozestup linií, % plochy vrtáků";
    public override string SettingsStopKey => "Klávesa „Zastavit vše“";

    public override string MinerColumn => "Těžař";
    public override string ResourcesColumn => "Zdroje";
    public override string CargoColumn => "Náklad";
    public override string OreColumn => "Ruda";
    public override string StartButton => "Start";
    public override string DockButton => "Zadokovat";
    public override string StopButton => "Stop";
    public override string DockAllButton => "Zadokovat vše";
    public override string StopAllButton => "Zastavit vše";
    public override string CloseButton => "Zavřít";
    public override string MinerSetupTitle => "Nastavení těžaře";
    public override string SetupUsePlugin(int percent) => $"Použít nastavení pluginu ({Percent(percent)})";
    public override string ApplyButton => "Použít";
    public override string CancelButton => "Zrušit";
    public override string SetupLocked => "Těžař letí: změny platí pro jeho další cestu.";
    public override string NoMiners => "Nenalezeni žádní těžaři se štítkem";
    public override string OreUnreadable => "příliš daleko pro spočítání";
    public override string Battery(string charge) => $"Baterie {charge}";
    public override string Hydrogen(string level) => $"Vodík {level}";

    public override string InfoProblems => "Problémy";
    public override string InfoNoAntenna => "Žádná anténa";
    public override string InfoNoOreDetector => "Žádný detektor rudy";
    public override string InfoDrillDirectionUnclear => "Směr vrtáků je nejasný";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Vrtáky: dolů" : "Vrtáky: vpřed";
    public override string InfoNoThrust(string directions) => $"Žádný tah: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Vpřed",
        ShipDirection.Back => "Vzad",
        ShipDirection.Left => "Vlevo",
        ShipDirection.Right => "Vpravo",
        ShipDirection.Up => "Nahoru",
        _ => "Dolů",
    };
    public override string InfoMassSection => "Hmotnost a náklad";
    public override string InfoShipMass => "Hmotnost lodi";
    public override string InfoFullMass => "Celková hmotnost (loď + limit nákladu)";
    public override string InfoCargoLimit => "Limit nákladu";
    public override string InfoStorage => "Sklad";
    public override string InfoThrustSection => "Tah podél vrtáků";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Vesmír";
    public override string InfoSpaceNote => "Vesmír: maximální náklad";
    public override string InfoGravityNote(string gravity) => $"{gravity}: udržitelná celková hmotnost";
    public override string InfoWeakest => "nejslabší";
    public override string InfoEnginesSection => "Motory a energie";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Motory vodíkové" : "Motory elektrické";
    public override string InfoGyroscopes => "Gyroskopy";
    public override string InfoBattery => "Baterie";
    public override string InfoHydrogen => "Vodík";
    public override string InfoOtherPower => "Jiná energie";
    public override string InfoNone => "žádné";
    public override string InfoPowerDraw => "Spotřeba";
    public override string InfoFlightPower => "Výkon pro let";
    public override string InfoMiningSection => "Těžba";
    public override string InfoDrills => "Vrtáky";
    public override string InfoDrillArea => "Plocha vrtáků";
    public override string InfoOreDetector => "Detektor rudy";
    public override string InfoLinkSection => "Spojení";
    public override string InfoAntenna => "Anténa";
    public override string InfoPresent => "je";
    public override string InfoNotFound => "nenalezena";
    public override string InfoRegistrationGrid => "Registrační grid";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} z {Kilowatts(supply)}";

    public override string Ready => "Připraven";
    public override string MinerLost => "Ztracen: žádný uložený let, dovezte ho k doku";
    public override string WaitsForPilot => "Čeká na pilota: Dock ho přivede domů";
    public override string PilotInControl => "Řídí pilot";
    public override string UnloadWaiting => "Čeká na vyložení";
    public override string Undocking => "Odpojování";
    public override string Turning => "Otáčení";
    public override string Braking => "Brzdění";
    public override string Docking => "Dokování";
    public override string UnloadWaitingBecause(string why) => $"Čeká na vyložení: {why}";
    public override string Done => "Hotovo, zadokován";
    public override string DoneBecause(string why) => $"Hotovo, zadokován: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "v bodě není žádná hornina",
        DoneReason.NoOreReached => "ruda nenalezena, jen hornina",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Hledání cesty domů";
    public override string FindWayHomeNoSignal => "Hledání cesty domů: žádný signál";
    public override string FindWayHomeMotherMoving => "Hledání cesty domů: registrační grid se pohybuje";
    public override string FindWayHomeBlocked => "Hledání cesty domů: cesta blokována, čekání";
    public override string Moving(double along, double length) => $"Pohyb {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Návrat {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Čeká na {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"čeká na {minerName}, který také čeká";
    public override string Drilling(double depth, double length) => $"Vrtání {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Couvání {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"uvízl v rudě {Whole(depth)}/{Whole(length)} m" : $"uvízl v hornině {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Není připraven: {why}";
    public override string Stopped(string why) => $"Zastaven: {why}";
    public override string ObstacleNamed(string name) => $"překážka - {name}";
    public override string UnknownObject => "neznámý objekt";
    public override string TerrainOrObject => "terén nebo objekt";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"dvě konstrukce se štítkem {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "zamčen více než jeden konektor",
        StartProblem.NotDockedOnMother => "není zadokován na registračním gridu",
        StartProblem.NoAntenna => "žádná anténa",
        StartProblem.NoOreDetector => "žádný detektor rudy",
        StartProblem.NoAntennaLink => "žádné anténní spojení",
        StartProblem.SomeoneInCockpit => "někdo je v kokpitu",
        StartProblem.SteeringModeActive => "aktivní řízení myší",
        StartProblem.NoFlightControls => "žádné ovládání letu",
        StartProblem.NoWorkingGyro => "žádný funkční gyroskop",
        StartProblem.ConnectorDirectionUnclear => "směr konektoru je nejasný",
        StartProblem.NoThrustAlongPath => "žádný tah podél trasy",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "žádný tah vpřed",
            ShipDirection.Back => "žádný tah vzad",
            ShipDirection.Left => "žádný tah vlevo",
            ShipDirection.Right => "žádný tah vpravo",
            ShipDirection.Up => "žádný tah nahoru",
            _ => "žádný tah dolů",
        },
        StartProblem.DrillDirectionUnclear => "směr vrtáků je nejasný",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "vrtáky míří dolů",
            DrillSide.Up => "vrtáky míří nahoru",
            _ => "vrtáky míří vpřed",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"výkon {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Nejdřív naplňte vodíkové nádrže ({refusal.Hydrogen * 100:0} % z {HydrogenRule.Minimum * 100:0} %)"),
        StartProblem.NoOreDetected => "ruda nezjištěna",
        StartProblem.OreTooSteep => "ruda je příliš strmá",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"nouzové zastavení ({emergencyKey})",
        StopReason.StopButton => "tlačítko stop",
        StopReason.OffLine => "mimo linii",
        StopReason.Rotated => "loď otočena",
        StopReason.TooFast => "příliš rychle",
        StopReason.WrongWay => "špatný směr",
        StopReason.MotherMoved => "registrační grid se pohnul",
        StopReason.PilotInCockpit => "někdo je v kokpitu",
        StopReason.TimeLimit => "časový limit",
        StopReason.Obstacle => "překážka",
        StopReason.DisconnectFailed => "odpojení selhalo",
        StopReason.ParkingBrakeOn => "parkovací brzda stále zapnuta",
        StopReason.SteeringModeActive => "aktivní řízení myší",
        StopReason.DampenersOff => "tlumiče vypnuty",
        StopReason.NoThrust => "žádný tah",
        StopReason.GyroLost => "žádný funkční gyroskop",
        StopReason.ShipLost => "loď ztracena",
        StopReason.WorldClosing => "svět se zavírá",
        StopReason.TurnFailed => "otočení selhalo",
        StopReason.BackOutBlocked => "couvání blokováno",
        StopReason.DockingFailed => "dokování selhalo",
        StopReason.Stuck => "uvízl",
        StopReason.Blocked => "zablokováno, nutný zásah pilota",
        StopReason.NotMovingDocked => "po odpojení se nehýbe, zadokován",
        StopReason.NotMovingNotDocked => "po odpojení se nehýbe, nezadokován",
        StopReason.HomeNoPowerDocked => "základna nemá energii, zadokován",
        StopReason.HomeNoPowerNotDocked => "základna nemá energii, nezadokován",
        StopReason.CannotHoldDocked => "neudrží pozici, zadokován",
        StopReason.CannotHoldNotDocked => "neudrží pozici, nezadokován",
        StopReason.ThrustersDidNotStart => "motory nenaběhly, zadokován",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "těžaři na sebe čekají",
        _ => "chyba (viz log)",
    };
}
