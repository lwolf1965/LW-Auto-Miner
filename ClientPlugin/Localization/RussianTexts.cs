using System;
using System.Globalization;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The Russian texts, shown when the game language is Russian. Written by Claude, not yet reviewed by a native speaker.
/// The English texts are the reference (ScreenTextTests).
/// </summary>
internal sealed class RussianTexts : UiTexts
{
    public override string SettingsTitle => "Настройки LW Auto Miner";
    public override string SettingsMinCells => "Минимум ячеек руды (линии и список)";
    public override string SettingsSpacing => "Шаг линий, % от площади бура";
    public override string SettingsStopKey => "Клавиша «Стоп для всех»";

    public override string MinerColumn => "Шахтёр";
    public override string ResourcesColumn => "Ресурсы";
    public override string CargoColumn => "Груз";
    public override string OreColumn => "Руда";
    public override string StartButton => "Старт";
    public override string DockButton => "Стыковка";
    public override string StopButton => "Стоп";
    public override string DockAllButton => "Стыковка всех";
    public override string StopAllButton => "Стоп всех";
    public override string CloseButton => "Закрыть";
    public override string NoMiners => "Шахтёры с тегом не найдены";
    public override string OreRow(string ore, double distance, string amount) =>
        $"{ore} · {distance:0} м · {amount}";
    /// <summary>Thousands of tonnes as кт and millions as Мт, so a big deposit stays short.</summary>
    public override string OreTonnes(double tonnes) => tonnes >= 1_000_000 ? $"~{TwoDigits(tonnes / 1_000_000)} Мт"
        : tonnes >= 1000 ? $"~{TwoDigits(tonnes / 1000)} кт" : $"~{TwoDigits(tonnes)} т";
    public override string OreNotCounted => "… т";
    public override string OreUnreadable => "слишком далеко";

    /// <summary>Two significant digits, a space between thousands, a comma for decimals.</summary>
    private static string TwoDigits(double value)
    {
        if (value <= 0) return "0";
        double step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
        double rounded = Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
        return rounded >= 10
            ? rounded.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ')
            : rounded.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private static string Decimal(double value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');

    public override string Battery(string charge) => "Батарея " + charge;
    public override string Hydrogen(string level) => "Водород " + level;
    public override string Percent(double percent) => $"{percent:0}%";
    public override string Cargo(double tonnes, double? max) => $"{tonnes:0} / {max?.ToString("0") ?? NoValue} т";

    public override string InfoProblems => "Проблемы";
    public override string InfoNoAntenna => "Нет антенны";
    public override string InfoNoOreDetector => "Нет детектора руды";
    public override string InfoDrillDirectionUnclear => "Направление буров неясно";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Буры: вниз" : "Буры: вперёд";
    public override string InfoNoThrust(string directions) => "Нет тяги: " + directions;
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Вперёд",
        ShipDirection.Back => "Назад",
        ShipDirection.Left => "Влево",
        ShipDirection.Right => "Вправо",
        ShipDirection.Up => "Вверх",
        _ => "Вниз",
    };
    public override string InfoMassSection => "Масса и груз";
    public override string InfoShipMass => "Масса корабля";
    public override string InfoFullMass => "Полная масса (корабль + лимит груза)";
    public override string InfoCargoLimit => "Лимит груза";
    public override string InfoStorage => "Хранилище";
    public override string InfoThrustSection => "Тяга вдоль буров";
    public override string InfoKilonewtons => "кН";
    public override string InfoSpace => "Космос";
    public override string InfoSpaceNote => "Космос: максимальный груз";
    public override string InfoGravityNote(string gravity) => gravity + ": удерживаемая полная масса";
    public override string InfoWeakest => "слабейшая";
    public override string InfoEnginesSection => "Двигатели и питание";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Двигатели водородные" : "Двигатели электрические";
    public override string InfoGyroscopes => "Гироскопы";
    public override string InfoBattery => "Батарея";
    public override string InfoHydrogen => "Водород";
    public override string InfoOtherPower => "Прочее питание";
    public override string InfoNone => "нет";
    public override string InfoPowerDraw => "Потребление";
    public override string InfoFlightPower => "Мощность для полёта";
    public override string InfoMiningSection => "Добыча";
    public override string InfoDrills => "Буры";
    public override string InfoDrillArea => "Площадь буров";
    public override string InfoOreDetector => "Детектор руды";
    public override string InfoLinkSection => "Связь";
    public override string InfoAntenna => "Антенна";
    public override string InfoPresent => "есть";
    public override string InfoNotFound => "не найдена";
    public override string InfoMotherShip => "Материнский корабль";
    public override string Number(double value, int decimals) =>
        Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString("N" + decimals, CultureInfo.InvariantCulture).Replace(',', ' ').Replace('.', ',');
    public override string TonnesValue(double tonnes, int decimals) => Number(tonnes, decimals) + " т";
    public override string GravityValue(double g) => Decimal(g, "0.00") + " g";
    public override string WorkingOf(int working, int total) => $"{working} / {total}";
    public override string CountOf(string name, int count) => $"{name} × {count}";
    public override string Kilowatts(double kilowatts) => Number(kilowatts, 0) + " кВт";
    public override string NeedOfSupply(double need, double supply) => $"{Number(need, 0)} из {Kilowatts(supply)}";
    public override string Metres(double metres) => Number(metres, 0) + " м";
    public override string AreaValue(double width, double height) =>
        Decimal(width, "0.0") + " × " + Decimal(height, "0.0") + " м";

    public override string Ready => "Готов";
    public override string MinerLost => "Потерян: нет сохранённого полёта, верните его к доку";
    public override string PilotInControl => "Пилот управляет";
    public override string UnloadWaiting => "Ждёт разгрузки";
    public override string Undocking => "Расстыковка";
    public override string Turning => "Поворот";
    public override string Braking => "Торможение";
    public override string Docking => "Стыковка";
    public override string UnloadWaitingBecause(string why) => "Ждёт разгрузки: " + why;
    public override string Done => "Готово, в доке";
    public override string DoneBecause(string why) => "Готово, в доке: " + why;
    public override string Describe(DoneReason reason) => reason switch
        {
            DoneReason.NoRockAtMarker => "в метке нет породы",
            DoneReason.NoOreReached => "руда не найдена, только порода",
            _ => Describe(new StartRefusal(StartProblem.NoOreDetected))
        };
    public override string FindWayHome => "Поиск пути домой";
    public override string FindWayHomeNoSignal => "Поиск пути домой: нет сигнала";
    public override string FindWayHomeMotherMoving => "Поиск пути домой: материнский корабль движется";
    public override string FindWayHomeBlocked => "Поиск пути домой: путь закрыт, ожидание";
    public override string Moving(double along, double length) => $"Движение {along:0} / {length:0} м";
    public override string Returning(double along, double length) => $"Возврат {along:0} / {length:0} м";
    public override string WaitingFor(string minerName) => "Ждёт " + minerName;
    public override string WaitingForOneThatWaits(string minerName) => $"ждёт {minerName}, который тоже ждёт";
    public override string Drilling(double depth, double length) => $"Бурение {depth:0}/{length:0} м";
    public override string BackingOut(double depth, double length) => $"Выход назад {depth:0}/{length:0} м";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"застрял в руде {depth:0}/{length:0} м" : $"застрял в породе {depth:0}/{length:0} м";

    public override string NotReady(string why) => "Не готов: " + why;
    public override string Stopped(string why) => "Остановлен: " + why;
    public override string ObstacleNamed(string name) => "препятствие - " + name;
    public override string UnknownObject => "неизвестный объект";
    public override string TerrainOrObject => "рельеф или объект";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => "два грида с тегом " + refusal.Tag,
        StartProblem.NoMotherTag => "нет тега материнского корабля",
        StartProblem.SeveralConnectorsLocked => "заблокирован более чем один коннектор",
        StartProblem.NotDockedOnMother => "не состыкован с материнским кораблём",
        StartProblem.NoAntenna => "нет антенны",
        StartProblem.NoOreDetector => "нет детектора руды",
        StartProblem.NoAntennaLink => "нет связи по антенне",
        StartProblem.SomeoneInCockpit => "в кабине кто-то есть",
        StartProblem.SteeringModeActive => "включено управление мышью",
        StartProblem.NoFlightControls => "нет органов управления полётом",
        StartProblem.NoWorkingGyro => "нет рабочего гироскопа",
        StartProblem.ConnectorDirectionUnclear => "направление коннектора неясно",
        StartProblem.NoThrustAlongPath => "нет тяги вдоль пути",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "нет тяги вперёд",
            ShipDirection.Back => "нет тяги назад",
            ShipDirection.Left => "нет тяги влево",
            ShipDirection.Right => "нет тяги вправо",
            ShipDirection.Up => "нет тяги вверх",
            _ => "нет тяги вниз",
        },
        StartProblem.DrillDirectionUnclear => "направление буров неясно",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "буры смотрят вниз",
            DrillSide.Up => "буры смотрят вверх",
            _ => "буры смотрят вперёд",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"мощность {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} кВт"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Сначала заполните водородные баки ({refusal.Hydrogen * 100:0}% из {HydrogenRule.Minimum * 100:0}%)"),
        StartProblem.NoOreDetected => "руда не обнаружена",
        StartProblem.OreTooSteep => "руда слишком круто",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => "аварийный стоп (" + emergencyKey + ")",
        StopReason.StopButton => "кнопка «Стоп»",
        StopReason.OffLine => "сход с линии",
        StopReason.Rotated => "корабль повёрнут",
        StopReason.TooFast => "слишком быстро",
        StopReason.WrongWay => "неверное направление",
        StopReason.MotherMoved => "материнский корабль сдвинулся",
        StopReason.PilotInCockpit => "в кабине кто-то есть",
        StopReason.TimeLimit => "лимит времени",
        StopReason.Obstacle => "препятствие",
        StopReason.DisconnectFailed => "расстыковка не удалась",
        StopReason.ParkingBrakeOn => "стояночный тормоз ещё включён",
        StopReason.SteeringModeActive => "включено управление мышью",
        StopReason.DampenersOff => "демпферы выключены",
        StopReason.NoThrust => "нет тяги",
        StopReason.GyroLost => "нет рабочего гироскопа",
        StopReason.ShipLost => "корабль потерян",
        StopReason.WorldClosing => "мир закрывается",
        StopReason.TurnFailed => "поворот не удался",
        StopReason.BackOutBlocked => "выход назад заблокирован",
        StopReason.DockingFailed => "стыковка не удалась",
        StopReason.Stuck => "застрял",
        StopReason.NotMovingDocked => "не движется после расстыковки, в доке",
        StopReason.NotMovingNotDocked => "не движется после расстыковки, не в доке",
        StopReason.HomeNoPowerDocked => "дома нет питания, в доке",
        StopReason.HomeNoPowerNotDocked => "дома нет питания, не в доке",
        StopReason.CannotHoldDocked => "не держит позицию, в доке",
        StopReason.CannotHoldNotDocked => "не держит позицию, не в доке",
        StopReason.ThrustersDidNotStart => "двигатели не запустились, в доке",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "шахтёры ждут друг друга",
        _ => "ошибка (см. лог)",
    };
}
