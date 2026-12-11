using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "zh-Hant". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class ChineseTraditionalTexts : UiTexts
{
    public override string Code => "zh-Hant";
    protected override NumberStyle Numbers => NumberStyle.CommaGrouped;

    public override string SettingsTitle => "LW Auto Miner 設定";
    public override string SettingsMinCells => "最少礦石格數（路線和清單）";
    public override string SettingsSpacing => "路線間距，鑽頭面積的 %";
    public override string SettingsStopKey => "全部停止按鍵";

    public override string MinerColumn => "採礦船";
    public override string ResourcesColumn => "資源";
    public override string CargoColumn => "貨物";
    public override string OreColumn => "礦石";
    public override string StartButton => "開始";
    public override string DockButton => "對接";
    public override string StopButton => "停止";
    public override string DockAllButton => "全部對接";
    public override string StopAllButton => "全部停止";
    public override string CloseButton => "關閉";
    public override string MinerSetupTitle => "採礦船設定";
    public override string SetupUsePlugin(int percent) => $"使用外掛設定（{Percent(percent)}）";
    public override string ApplyButton => "套用";
    public override string CancelButton => "取消";
    public override string SetupLocked => "採礦船正在飛行：變更將在下次出航時生效。";
    public override string NoMiners => "找不到帶標籤的採礦船";
    public override string OreUnreadable => "太遠，無法計數";
    public override string Battery(string charge) => $"電池 {charge}";
    public override string Hydrogen(string level) => $"氫氣 {level}";

    public override string InfoProblems => "問題";
    public override string InfoNoAntenna => "無天線";
    public override string InfoNoOreDetector => "無礦石偵測器";
    public override string InfoDrillDirectionUnclear => "鑽頭方向不明";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "鑽頭：向下" : "鑽頭：向前";
    public override string InfoNoThrust(string directions) => $"無推力：{directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "前",
        ShipDirection.Back => "後",
        ShipDirection.Left => "左",
        ShipDirection.Right => "右",
        ShipDirection.Up => "上",
        _ => "下",
    };
    public override string InfoMassSection => "質量與貨物";
    public override string InfoShipMass => "艦船質量";
    public override string InfoFullMass => "總質量（艦船 + 貨物上限）";
    public override string InfoCargoLimit => "貨物上限";
    public override string InfoStorage => "儲存";
    public override string InfoThrustSection => "沿鑽頭方向的推力";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "太空";
    public override string InfoSpaceNote => "太空：最大貨物";
    public override string InfoGravityNote(string gravity) => $"{gravity}：可承載的總質量";
    public override string InfoWeakest => "最弱";
    public override string InfoEnginesSection => "引擎與電力";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "推進器（氫）" : "推進器（電）";
    public override string InfoGyroscopes => "陀螺儀";
    public override string InfoBattery => "電池";
    public override string InfoHydrogen => "氫氣";
    public override string InfoOtherPower => "其他電力";
    public override string InfoNone => "無";
    public override string InfoPowerDraw => "耗電";
    public override string InfoFlightPower => "飛行功率";
    public override string InfoMiningSection => "採礦";
    public override string InfoDrills => "鑽頭";
    public override string InfoDrillArea => "鑽頭面積";
    public override string InfoOreDetector => "礦石偵測器";
    public override string InfoLinkSection => "通訊";
    public override string InfoAntenna => "天線";
    public override string InfoPresent => "有";
    public override string InfoNotFound => "找不到";
    public override string InfoRegistrationGrid => "登記網格";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Kilowatts(supply)} 中的 {Number(need, 0)}";

    public override string Ready => "就緒";
    public override string MinerLost => "遺失：沒有已儲存的航線，請飛回基地";
    public override string WaitsForPilot => "等待駕駛員：可用 Dock 返回基地";
    public override string PilotInControl => "飛行員控制中";
    public override string UnloadWaiting => "等待卸貨";
    public override string Undocking => "正在解除對接";
    public override string Turning => "正在轉向";
    public override string Braking => "正在煞車";
    public override string Docking => "正在對接";
    public override string UnloadWaitingBecause(string why) => $"等待卸貨：{why}";
    public override string Done => "完成，已對接";
    public override string DoneBecause(string why) => $"完成，已對接：{why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "標記處沒有岩石",
        DoneReason.NoOreReached => "找不到礦石，只有岩石",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "正在尋找回家的路";
    public override string FindWayHomeNoSignal => "正在尋找回家的路：無訊號";
    public override string FindWayHomeMotherMoving => "正在尋找回家的路：登記網格正在移動";
    public override string FindWayHomeBlocked => "正在尋找回家的路：路被擋住，等待中";
    public override string Moving(double along, double length) => $"移動 {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"返回 {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"等待 {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"等待 {minerName}，對方也在等待";
    public override string Drilling(double depth, double length) => $"鑽探中 {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"正在後退 {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"卡在礦石中 {Whole(depth)}/{Whole(length)} m" : $"卡在岩石中 {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"未就緒：{why}";
    public override string Stopped(string why) => $"已停止：{why}";
    public override string ObstacleNamed(string name) => $"障礙物 - {name}";
    public override string UnknownObject => "未知物體";
    public override string TerrainOrObject => "地形或物體";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"有兩個帶標籤 {refusal.Tag} 的網格",
        StartProblem.SeveralConnectorsLocked => "有多個連接器已鎖定",
        StartProblem.NotDockedOnMother => "未對接到登記網格",
        StartProblem.NoAntenna => "無天線",
        StartProblem.NoOreDetector => "無礦石偵測器",
        StartProblem.NoAntennaLink => "無天線連線",
        StartProblem.SomeoneInCockpit => "駕駛艙裡有人",
        StartProblem.SteeringModeActive => "滑鼠瞄準操控已啟用",
        StartProblem.NoFlightControls => "無飛行控制裝置",
        StartProblem.NoWorkingGyro => "無可用陀螺儀",
        StartProblem.ConnectorDirectionUnclear => "連接器方向不明",
        StartProblem.NoThrustAlongPath => "沿路徑無推力",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "向前無推力",
            ShipDirection.Back => "向後無推力",
            ShipDirection.Left => "向左無推力",
            ShipDirection.Right => "向右無推力",
            ShipDirection.Up => "向上無推力",
            _ => "向下無推力",
        },
        StartProblem.DrillDirectionUnclear => "鑽頭方向不明",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "鑽頭朝下",
            DrillSide.Up => "鑽頭朝上",
            _ => "鑽頭朝前",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"功率 {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"請先加滿氫氣罐（{refusal.Hydrogen * 100:0}% / {HydrogenRule.Minimum * 100:0}%）"),
        StartProblem.NoOreDetected => "未偵測到礦石",
        StartProblem.OreTooSteep => "礦石坡度太陡",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"緊急停止（{emergencyKey}）",
        StopReason.StopButton => "停止按鈕",
        StopReason.OffLine => "偏離路線",
        StopReason.Rotated => "艦船已旋轉",
        StopReason.TooFast => "速度過快",
        StopReason.WrongWay => "方向錯誤",
        StopReason.MotherMoved => "登記網格移動了",
        StopReason.PilotInCockpit => "駕駛艙裡有人",
        StopReason.TimeLimit => "時間限制",
        StopReason.Obstacle => "障礙物",
        StopReason.DisconnectFailed => "解除連接失敗",
        StopReason.ParkingBrakeOn => "駐車煞車仍未鬆開",
        StopReason.SteeringModeActive => "滑鼠瞄準操控已啟用",
        StopReason.DampenersOff => "阻尼器已關閉",
        StopReason.NoThrust => "無推力",
        StopReason.GyroLost => "無可用陀螺儀",
        StopReason.ShipLost => "艦船遺失",
        StopReason.WorldClosing => "世界正在關閉",
        StopReason.TurnFailed => "轉向失敗",
        StopReason.BackOutBlocked => "後退受阻",
        StopReason.DockingFailed => "對接失敗",
        StopReason.Stuck => "卡住",
        StopReason.Blocked => "被阻擋，需要飛行員介入",
        StopReason.NotMovingDocked => "解除對接後不動，已對接",
        StopReason.NotMovingNotDocked => "解除對接後不動，未對接",
        StopReason.HomeNoPowerDocked => "基地沒有電力，已對接",
        StopReason.HomeNoPowerNotDocked => "基地沒有電力，未對接",
        StopReason.CannotHoldDocked => "無法保持位置，已對接",
        StopReason.CannotHoldNotDocked => "無法保持位置，未對接",
        StopReason.ThrustersDidNotStart => "推進器未啟動，已對接",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "採礦船互相等待",
        _ => "錯誤（見記錄）",
    };
}
