using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "ja". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class JapaneseTexts : UiTexts
{
    public override string Code => "ja";
    protected override NumberStyle Numbers => NumberStyle.CommaGrouped;

    public override string SettingsTitle => "LW Auto Miner 設定";
    public override string SettingsMinCells => "鉱石セルの最小数（ラインとリスト）";
    public override string SettingsSpacing => "ライン間隔（ドリル面積の%）";
    public override string SettingsStopKey => "全停止キー";

    public override string MinerColumn => "採掘機";
    public override string ResourcesColumn => "リソース";
    public override string CargoColumn => "貨物";
    public override string OreColumn => "鉱石";
    public override string StartButton => "開始";
    public override string DockButton => "ドッキング";
    public override string StopButton => "停止";
    public override string DockAllButton => "全機ドッキング";
    public override string StopAllButton => "全機停止";
    public override string CloseButton => "閉じる";
    public override string MinerSetupTitle => "採掘機の設定";
    public override string SetupUsePlugin(int percent) => $"プラグインの設定を使う（{Percent(percent)}）";
    public override string ApplyButton => "適用";
    public override string CancelButton => "キャンセル";
    public override string SetupLocked => "採掘機は飛行中です。変更は次の飛行から適用されます。";
    public override string NoMiners => "タグ付きの採掘機が見つかりません";
    public override string OreUnreadable => "遠すぎて計算できません";
    public override string Battery(string charge) => $"バッテリー {charge}";
    public override string Hydrogen(string level) => $"水素 {level}";

    public override string InfoProblems => "問題";
    public override string InfoNoAntenna => "アンテナなし";
    public override string InfoNoOreDetector => "鉱石探知機なし";
    public override string InfoDrillDirectionUnclear => "ドリルの向きが不明";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "ドリル：下方" : "ドリル：前方";
    public override string InfoNoThrust(string directions) => $"推力なし：{directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "前方",
        ShipDirection.Back => "後方",
        ShipDirection.Left => "左",
        ShipDirection.Right => "右",
        ShipDirection.Up => "上",
        _ => "下",
    };
    public override string InfoMassSection => "質量と貨物";
    public override string InfoShipMass => "船の質量";
    public override string InfoFullMass => "総質量（船＋貨物上限）";
    public override string InfoCargoLimit => "貨物上限";
    public override string InfoStorage => "ストレージ";
    public override string InfoThrustSection => "ドリル方向の推力";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "宇宙";
    public override string InfoSpaceNote => "宇宙：最大貨物";
    public override string InfoGravityNote(string gravity) => $"{gravity}：保持できる総質量";
    public override string InfoWeakest => "最小";
    public override string InfoEnginesSection => "エンジンと電力";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "スラスター（水素）" : "スラスター（電気）";
    public override string InfoGyroscopes => "ジャイロスコープ";
    public override string InfoBattery => "バッテリー";
    public override string InfoHydrogen => "水素";
    public override string InfoOtherPower => "その他の電力";
    public override string InfoNone => "なし";
    public override string InfoPowerDraw => "消費電力";
    public override string InfoFlightPower => "飛行電力";
    public override string InfoMiningSection => "採掘";
    public override string InfoDrills => "ドリル";
    public override string InfoDrillArea => "ドリル面積";
    public override string InfoOreDetector => "鉱石探知機";
    public override string InfoLinkSection => "通信";
    public override string InfoAntenna => "アンテナ";
    public override string InfoPresent => "あり";
    public override string InfoNotFound => "見つかりません";
    public override string InfoRegistrationGrid => "登録グリッド";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Kilowatts(supply)}中{Number(need, 0)}";

    public override string Ready => "準備完了";
    public override string MinerLost => "迷子：保存された飛行がありません。ドックまで飛ばしてください";
    public override string WaitsForPilot => "パイロット待ち：Dockで帰還させられます";
    public override string PilotInControl => "パイロットが操縦中";
    public override string UnloadWaiting => "荷下ろし待ち";
    public override string Undocking => "ドッキング解除中";
    public override string Turning => "旋回中";
    public override string Braking => "減速中";
    public override string Docking => "ドッキング中";
    public override string UnloadWaitingBecause(string why) => $"荷下ろし待ち：{why}";
    public override string Done => "完了、ドッキング済み";
    public override string DoneBecause(string why) => $"完了、ドッキング済み：{why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "マーカーに岩がありません",
        DoneReason.NoOreReached => "鉱石が見つかりません。岩のみ",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "帰路を探索中";
    public override string FindWayHomeNoSignal => "帰路を探索中：信号なし";
    public override string FindWayHomeMotherMoving => "帰路を探索中：登録グリッドが移動中";
    public override string FindWayHomeBlocked => "帰路を探索中：道がふさがれています。待機中";
    public override string Moving(double along, double length) => $"移動中 {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"帰還中 {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"{minerName}を待機中";
    public override string WaitingForOneThatWaits(string minerName) => $"{minerName}を待機中（相手も待機中）";
    public override string Drilling(double depth, double length) => $"掘削中 {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"後退中 {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"鉱石内で動けません {Whole(depth)}/{Whole(length)} m" : $"岩内で動けません {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"未準備：{why}";
    public override string Stopped(string why) => $"停止：{why}";
    public override string ObstacleNamed(string name) => $"障害物 - {name}";
    public override string UnknownObject => "不明な物体";
    public override string TerrainOrObject => "地形または物体";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"タグ {refusal.Tag} のグリッドが2つあります",
        StartProblem.SeveralConnectorsLocked => "複数のコネクターがロックされています",
        StartProblem.NotDockedOnMother => "登録グリッドにドッキングしていません",
        StartProblem.NoAntenna => "アンテナなし",
        StartProblem.NoOreDetector => "鉱石探知機なし",
        StartProblem.NoAntennaLink => "アンテナ接続なし",
        StartProblem.SomeoneInCockpit => "コックピットに誰かがいます",
        StartProblem.SteeringModeActive => "マウス操縦が有効です",
        StartProblem.NoFlightControls => "飛行制御装置なし",
        StartProblem.NoWorkingGyro => "動作するジャイロスコープなし",
        StartProblem.ConnectorDirectionUnclear => "コネクターの向きが不明",
        StartProblem.NoThrustAlongPath => "経路方向の推力なし",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "前方への推力なし",
            ShipDirection.Back => "後方への推力なし",
            ShipDirection.Left => "左への推力なし",
            ShipDirection.Right => "右への推力なし",
            ShipDirection.Up => "上への推力なし",
            _ => "下への推力なし",
        },
        StartProblem.DrillDirectionUnclear => "ドリルの向きが不明",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "ドリルが下を向いています",
            DrillSide.Up => "ドリルが上を向いています",
            _ => "ドリルが前を向いています",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"電力 {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"先に水素タンクを満たしてください（{refusal.Hydrogen * 100:0}% / {HydrogenRule.Minimum * 100:0}%）"),
        StartProblem.NoOreDetected => "鉱石を検出できません",
        StartProblem.OreTooSteep => "鉱石の傾斜が急すぎます",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"緊急停止（{emergencyKey}）",
        StopReason.StopButton => "停止ボタン",
        StopReason.OffLine => "ラインから外れました",
        StopReason.Rotated => "船が回転しました",
        StopReason.TooFast => "速すぎます",
        StopReason.WrongWay => "方向が違います",
        StopReason.MotherMoved => "登録グリッドが動きました",
        StopReason.PilotInCockpit => "コックピットに誰かがいます",
        StopReason.TimeLimit => "時間制限",
        StopReason.Obstacle => "障害物",
        StopReason.DisconnectFailed => "切り離し失敗",
        StopReason.ParkingBrakeOn => "パーキングブレーキが解除されていません",
        StopReason.SteeringModeActive => "マウス操縦が有効です",
        StopReason.DampenersOff => "ダンパーがオフ",
        StopReason.NoThrust => "推力なし",
        StopReason.GyroLost => "動作するジャイロスコープなし",
        StopReason.ShipLost => "船を見失いました",
        StopReason.WorldClosing => "ワールドを終了中",
        StopReason.TurnFailed => "旋回失敗",
        StopReason.BackOutBlocked => "後退がふさがれています",
        StopReason.DockingFailed => "ドッキング失敗",
        StopReason.Stuck => "動けません",
        StopReason.Blocked => "進路が塞がれています。パイロットの操作が必要です",
        StopReason.NotMovingDocked => "切り離し後に動かない、ドッキング済み",
        StopReason.NotMovingNotDocked => "切り離し後に動かない、未ドッキング",
        StopReason.HomeNoPowerDocked => "拠点に電力がない、ドッキング済み",
        StopReason.HomeNoPowerNotDocked => "拠点に電力がない、未ドッキング",
        StopReason.CannotHoldDocked => "位置を保持できない、ドッキング済み",
        StopReason.CannotHoldNotDocked => "位置を保持できない、未ドッキング",
        StopReason.ThrustersDidNotStart => "スラスターが起動しない、ドッキング済み",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "採掘機が互いに待機中",
        _ => "エラー（ログ参照）",
    };
}
