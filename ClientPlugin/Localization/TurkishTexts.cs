using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "tr". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class TurkishTexts : UiTexts
{
    public override string Code => "tr";
    protected override NumberStyle Numbers => NumberStyle.European;
    public override string Percent(double percent) => $"%{Whole(percent)}";

    public override string SettingsTitle => "LW Auto Miner ayarları";
    public override string SettingsMinCells => "Asgari cevher hücresi (çizgiler ve liste)";
    public override string SettingsSpacing => "Çizgi aralığı, matkap alanının yüzdesi";
    public override string SettingsStopKey => "Tümünü durdur tuşu";

    public override string MinerColumn => "Madenci";
    public override string ResourcesColumn => "Kaynaklar";
    public override string CargoColumn => "Kargo";
    public override string OreColumn => "Cevher";
    public override string StartButton => "Başlat";
    public override string DockButton => "Kenetlen";
    public override string StopButton => "Durdur";
    public override string DockAllButton => "Tümünü kenetle";
    public override string StopAllButton => "Tümünü durdur";
    public override string CloseButton => "Kapat";
    public override string MinerSetupTitle => "Madenci ayarları";
    public override string SetupUsePlugin(int percent) => $"Eklenti ayarını kullan ({Percent(percent)})";
    public override string ApplyButton => "Uygula";
    public override string CancelButton => "İptal";
    public override string SetupLocked => "Madenci uçuşta: değişiklikler bir sonraki seferinde geçerli olur.";
    public override string NoMiners => "Etiketli madenci bulunamadı";
    public override string OreUnreadable => "sayılamayacak kadar uzak";
    public override string Battery(string charge) => $"Pil {charge}";
    public override string Hydrogen(string level) => $"Hidrojen {level}";

    public override string InfoProblems => "Sorunlar";
    public override string InfoNoAntenna => "Anten yok";
    public override string InfoNoOreDetector => "Cevher dedektörü yok";
    public override string InfoDrillDirectionUnclear => "Matkap yönü belirsiz";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Matkaplar: aşağı" : "Matkaplar: ileri";
    public override string InfoNoThrust(string directions) => $"İtiş yok: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "İleri",
        ShipDirection.Back => "Geri",
        ShipDirection.Left => "Sol",
        ShipDirection.Right => "Sağ",
        ShipDirection.Up => "Yukarı",
        _ => "Aşağı",
    };
    public override string InfoMassSection => "Kütle ve kargo";
    public override string InfoShipMass => "Gemi kütlesi";
    public override string InfoFullMass => "Toplam kütle (gemi + kargo sınırı)";
    public override string InfoCargoLimit => "Kargo sınırı";
    public override string InfoStorage => "Depo";
    public override string InfoThrustSection => "Matkaplar boyunca itiş";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Uzay";
    public override string InfoSpaceNote => "Uzay: azami kargo";
    public override string InfoGravityNote(string gravity) => $"{gravity}: taşınabilen toplam kütle";
    public override string InfoWeakest => "en zayıf";
    public override string InfoEnginesSection => "Motorlar ve güç";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Hidrojen iticiler" : "Elektrikli iticiler";
    public override string InfoGyroscopes => "Jiroskoplar";
    public override string InfoBattery => "Pil";
    public override string InfoHydrogen => "Hidrojen";
    public override string InfoOtherPower => "Diğer güç";
    public override string InfoNone => "yok";
    public override string InfoPowerDraw => "Tüketim";
    public override string InfoFlightPower => "Uçuş gücü";
    public override string InfoMiningSection => "Madencilik";
    public override string InfoDrills => "Matkaplar";
    public override string InfoDrillArea => "Matkap alanı";
    public override string InfoOreDetector => "Cevher dedektörü";
    public override string InfoLinkSection => "Bağlantı";
    public override string InfoAntenna => "Anten";
    public override string InfoPresent => "var";
    public override string InfoNotFound => "bulunamadı";
    public override string InfoRegistrationGrid => "Kayıt gridi";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} / {Kilowatts(supply)}";

    public override string Ready => "Hazır";
    public override string MinerLost => "Kayıp: kayıtlı uçuş yok, dok’a uçurun";
    public override string WaitsForPilot => "Pilotu bekliyor: Dock onu eve getirir";
    public override string PilotInControl => "Pilot kontrolde";
    public override string UnloadWaiting => "Boşaltma bekleniyor";
    public override string Undocking => "Ayrılıyor";
    public override string Turning => "Dönüyor";
    public override string Braking => "Frenliyor";
    public override string Docking => "Kenetleniyor";
    public override string UnloadWaitingBecause(string why) => $"Boşaltma bekleniyor: {why}";
    public override string Done => "Bitti, kenetli";
    public override string DoneBecause(string why) => $"Bitti, kenetli: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "işaretçide kaya yok",
        DoneReason.NoOreReached => "cevher bulunamadı, yalnızca kaya",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Eve dönüş yolu aranıyor";
    public override string FindWayHomeNoSignal => "Eve dönüş yolu aranıyor: sinyal yok";
    public override string FindWayHomeMotherMoving => "Eve dönüş yolu aranıyor: kayıt gridi hareket ediyor";
    public override string FindWayHomeBlocked => "Eve dönüş yolu aranıyor: yol kapalı, bekleniyor";
    public override string Moving(double along, double length) => $"Hareket {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Dönüş {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"{minerName} bekleniyor";
    public override string WaitingForOneThatWaits(string minerName) => $"{minerName} bekleniyor, o da bekliyor";
    public override string Drilling(double depth, double length) => $"Delme {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Geri çıkış {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"cevherde sıkıştı {Whole(depth)}/{Whole(length)} m" : $"kayada sıkıştı {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Hazır değil: {why}";
    public override string Stopped(string why) => $"Durduruldu: {why}";
    public override string ObstacleNamed(string name) => $"engel - {name}";
    public override string UnknownObject => "bilinmeyen nesne";
    public override string TerrainOrObject => "arazi veya nesne";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"{refusal.Tag} etiketli iki yapı",
        StartProblem.SeveralConnectorsLocked => "birden fazla konektör kilitli",
        StartProblem.NotDockedOnMother => "kayıt gridine kenetli değil",
        StartProblem.NoAntenna => "anten yok",
        StartProblem.NoOreDetector => "cevher dedektörü yok",
        StartProblem.NoAntennaLink => "anten bağlantısı yok",
        StartProblem.SomeoneInCockpit => "kokpitte biri var",
        StartProblem.SteeringModeActive => "fare ile yönlendirme açık",
        StartProblem.NoFlightControls => "uçuş kontrolü yok",
        StartProblem.NoWorkingGyro => "çalışan jiroskop yok",
        StartProblem.ConnectorDirectionUnclear => "konektör yönü belirsiz",
        StartProblem.NoThrustAlongPath => "yol boyunca itiş yok",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "ileri itiş yok",
            ShipDirection.Back => "geri itiş yok",
            ShipDirection.Left => "sola itiş yok",
            ShipDirection.Right => "sağa itiş yok",
            ShipDirection.Up => "yukarı itiş yok",
            _ => "aşağı itiş yok",
        },
        StartProblem.DrillDirectionUnclear => "matkap yönü belirsiz",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "matkaplar aşağı bakıyor",
            DrillSide.Up => "matkaplar yukarı bakıyor",
            _ => "matkaplar ileri bakıyor",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"güç {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Önce hidrojen tanklarını doldurun (%{refusal.Hydrogen * 100:0} / %{HydrogenRule.Minimum * 100:0})"),
        StartProblem.NoOreDetected => "cevher algılanmadı",
        StartProblem.OreTooSteep => "cevher çok dik",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"acil durdurma ({emergencyKey})",
        StopReason.StopButton => "durdur düğmesi",
        StopReason.OffLine => "çizgiden çıktı",
        StopReason.Rotated => "gemi döndü",
        StopReason.TooFast => "çok hızlı",
        StopReason.WrongWay => "yanlış yön",
        StopReason.MotherMoved => "kayıt gridi hareket etti",
        StopReason.PilotInCockpit => "kokpitte biri var",
        StopReason.TimeLimit => "süre sınırı",
        StopReason.Obstacle => "engel",
        StopReason.DisconnectFailed => "ayrılma başarısız",
        StopReason.ParkingBrakeOn => "park freni hâlâ açık",
        StopReason.SteeringModeActive => "fare ile yönlendirme açık",
        StopReason.DampenersOff => "sönümleyiciler kapalı",
        StopReason.NoThrust => "itiş yok",
        StopReason.GyroLost => "çalışan jiroskop yok",
        StopReason.ShipLost => "gemi kayboldu",
        StopReason.WorldClosing => "dünya kapanıyor",
        StopReason.TurnFailed => "dönüş başarısız",
        StopReason.BackOutBlocked => "geri çıkış engellendi",
        StopReason.DockingFailed => "kenetlenme başarısız",
        StopReason.Stuck => "sıkıştı",
        StopReason.Blocked => "engellendi, pilot müdahalesi gerekli",
        StopReason.NotMovingDocked => "ayrıldıktan sonra hareket etmiyor, kenetli",
        StopReason.NotMovingNotDocked => "ayrıldıktan sonra hareket etmiyor, kenetli değil",
        StopReason.HomeNoPowerDocked => "ana üssün gücü yok, kenetli",
        StopReason.HomeNoPowerNotDocked => "ana üssün gücü yok, kenetli değil",
        StopReason.CannotHoldDocked => "konumunu koruyamıyor, kenetli",
        StopReason.CannotHoldNotDocked => "konumunu koruyamıyor, kenetli değil",
        StopReason.ThrustersDidNotStart => "iticiler çalışmadı, kenetli",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "madenciler birbirini bekliyor",
        _ => "hata (günlüğe bakın)",
    };
}
