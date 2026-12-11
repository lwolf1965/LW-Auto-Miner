using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "zh-Hans". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class ChineseSimplifiedTexts : UiTexts
{
    public override string Code => "zh-Hans";
    protected override NumberStyle Numbers => NumberStyle.CommaGrouped;

    public override string SettingsTitle => "LW Auto Miner 设置";
    public override string SettingsMinCells => "最少矿石格数（线路和列表）";
    public override string SettingsSpacing => "线路间距，钻头面积的 %";
    public override string SettingsStopKey => "全部停止按键";

    public override string MinerColumn => "采矿船";
    public override string ResourcesColumn => "资源";
    public override string CargoColumn => "货物";
    public override string OreColumn => "矿石";
    public override string StartButton => "开始";
    public override string DockButton => "对接";
    public override string StopButton => "停止";
    public override string DockAllButton => "全部对接";
    public override string StopAllButton => "全部停止";
    public override string CloseButton => "关闭";
    public override string MinerSetupTitle => "采矿船设置";
    public override string SetupUsePlugin(int percent) => $"使用插件设置（{Percent(percent)}）";
    public override string ApplyButton => "应用";
    public override string CancelButton => "取消";
    public override string SetupLocked => "采矿船正在飞行：更改将在下次出航时生效。";
    public override string NoMiners => "未找到带标签的采矿船";
    public override string OreUnreadable => "太远，无法计数";
    public override string Battery(string charge) => $"电池 {charge}";
    public override string Hydrogen(string level) => $"氢气 {level}";

    public override string InfoProblems => "问题";
    public override string InfoNoAntenna => "无天线";
    public override string InfoNoOreDetector => "无矿石探测器";
    public override string InfoDrillDirectionUnclear => "钻头方向不明";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "钻头：向下" : "钻头：向前";
    public override string InfoNoThrust(string directions) => $"无推力：{directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "前",
        ShipDirection.Back => "后",
        ShipDirection.Left => "左",
        ShipDirection.Right => "右",
        ShipDirection.Up => "上",
        _ => "下",
    };
    public override string InfoMassSection => "质量与货物";
    public override string InfoShipMass => "舰船质量";
    public override string InfoFullMass => "总质量（舰船 + 货物上限）";
    public override string InfoCargoLimit => "货物上限";
    public override string InfoStorage => "存储";
    public override string InfoThrustSection => "沿钻头方向的推力";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "太空";
    public override string InfoSpaceNote => "太空：最大货物";
    public override string InfoGravityNote(string gravity) => $"{gravity}：可承载的总质量";
    public override string InfoWeakest => "最弱";
    public override string InfoEnginesSection => "引擎与电力";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "推进器（氢）" : "推进器（电）";
    public override string InfoGyroscopes => "陀螺仪";
    public override string InfoBattery => "电池";
    public override string InfoHydrogen => "氢气";
    public override string InfoOtherPower => "其他电力";
    public override string InfoNone => "无";
    public override string InfoPowerDraw => "耗电";
    public override string InfoFlightPower => "飞行功率";
    public override string InfoMiningSection => "采矿";
    public override string InfoDrills => "钻头";
    public override string InfoDrillArea => "钻头面积";
    public override string InfoOreDetector => "矿石探测器";
    public override string InfoLinkSection => "通信";
    public override string InfoAntenna => "天线";
    public override string InfoPresent => "有";
    public override string InfoNotFound => "未找到";
    public override string InfoRegistrationGrid => "登记网格";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Kilowatts(supply)} 中的 {Number(need, 0)}";

    public override string Ready => "就绪";
    public override string MinerLost => "丢失：没有已保存的航线，请飞回基地";
    public override string WaitsForPilot => "等待驾驶员：可用 Dock 返回基地";
    public override string PilotInControl => "飞行员控制中";
    public override string UnloadWaiting => "等待卸货";
    public override string Undocking => "正在解除对接";
    public override string Turning => "正在转向";
    public override string Braking => "正在制动";
    public override string Docking => "正在对接";
    public override string UnloadWaitingBecause(string why) => $"等待卸货：{why}";
    public override string Done => "完成，已对接";
    public override string DoneBecause(string why) => $"完成，已对接：{why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "标记处没有岩石",
        DoneReason.NoOreReached => "未找到矿石，只有岩石",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "正在寻找回家的路";
    public override string FindWayHomeNoSignal => "正在寻找回家的路：无信号";
    public override string FindWayHomeMotherMoving => "正在寻找回家的路：登记网格在移动";
    public override string FindWayHomeBlocked => "正在寻找回家的路：路被挡住，等待中";
    public override string Moving(double along, double length) => $"移动 {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"返回 {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"等待 {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"等待 {minerName}，对方也在等待";
    public override string Drilling(double depth, double length) => $"钻探中 {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"正在后退 {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"卡在矿石中 {Whole(depth)}/{Whole(length)} m" : $"卡在岩石中 {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"未就绪：{why}";
    public override string Stopped(string why) => $"已停止：{why}";
    public override string ObstacleNamed(string name) => $"障碍物 - {name}";
    public override string UnknownObject => "未知物体";
    public override string TerrainOrObject => "地形或物体";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"有两个带标签 {refusal.Tag} 的网格",
        StartProblem.SeveralConnectorsLocked => "有多个连接器已锁定",
        StartProblem.NotDockedOnMother => "未对接到登记网格",
        StartProblem.NoAntenna => "无天线",
        StartProblem.NoOreDetector => "无矿石探测器",
        StartProblem.NoAntennaLink => "无天线连接",
        StartProblem.SomeoneInCockpit => "驾驶舱里有人",
        StartProblem.SteeringModeActive => "鼠标瞄准操控已启用",
        StartProblem.NoFlightControls => "无飞行控制装置",
        StartProblem.NoWorkingGyro => "无可用陀螺仪",
        StartProblem.ConnectorDirectionUnclear => "连接器方向不明",
        StartProblem.NoThrustAlongPath => "沿路径无推力",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "向前无推力",
            ShipDirection.Back => "向后无推力",
            ShipDirection.Left => "向左无推力",
            ShipDirection.Right => "向右无推力",
            ShipDirection.Up => "向上无推力",
            _ => "向下无推力",
        },
        StartProblem.DrillDirectionUnclear => "钻头方向不明",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "钻头朝下",
            DrillSide.Up => "钻头朝上",
            _ => "钻头朝前",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"功率 {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"请先加满氢气罐（{refusal.Hydrogen * 100:0}% / {HydrogenRule.Minimum * 100:0}%）"),
        StartProblem.NoOreDetected => "未检测到矿石",
        StartProblem.OreTooSteep => "矿石坡度太陡",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"紧急停止（{emergencyKey}）",
        StopReason.StopButton => "停止按钮",
        StopReason.OffLine => "偏离路线",
        StopReason.Rotated => "舰船已旋转",
        StopReason.TooFast => "速度过快",
        StopReason.WrongWay => "方向错误",
        StopReason.MotherMoved => "登记网格移动了",
        StopReason.PilotInCockpit => "驾驶舱里有人",
        StopReason.TimeLimit => "时间限制",
        StopReason.Obstacle => "障碍物",
        StopReason.DisconnectFailed => "解除连接失败",
        StopReason.ParkingBrakeOn => "驻车制动仍未松开",
        StopReason.SteeringModeActive => "鼠标瞄准操控已启用",
        StopReason.DampenersOff => "阻尼器已关闭",
        StopReason.NoThrust => "无推力",
        StopReason.GyroLost => "无可用陀螺仪",
        StopReason.ShipLost => "舰船丢失",
        StopReason.WorldClosing => "世界正在关闭",
        StopReason.TurnFailed => "转向失败",
        StopReason.BackOutBlocked => "后退受阻",
        StopReason.DockingFailed => "对接失败",
        StopReason.Stuck => "卡住",
        StopReason.Blocked => "被阻挡，需要飞行员介入",
        StopReason.NotMovingDocked => "解除对接后不动，已对接",
        StopReason.NotMovingNotDocked => "解除对接后不动，未对接",
        StopReason.HomeNoPowerDocked => "基地没有电力，已对接",
        StopReason.HomeNoPowerNotDocked => "基地没有电力，未对接",
        StopReason.CannotHoldDocked => "无法保持位置，已对接",
        StopReason.CannotHoldNotDocked => "无法保持位置，未对接",
        StopReason.ThrustersDidNotStart => "推进器未启动，已对接",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "采矿船互相等待",
        _ => "错误（见日志）",
    };
}
