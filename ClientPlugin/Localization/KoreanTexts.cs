using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "ko". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class KoreanTexts : UiTexts
{
    public override string Code => "ko";
    protected override NumberStyle Numbers => NumberStyle.CommaGrouped;

    public override string SettingsTitle => "LW Auto Miner 설정";
    public override string SettingsMinCells => "최소 광석 셀 수 (선 및 목록)";
    public override string SettingsSpacing => "선 간격, 드릴 면적의 %";
    public override string SettingsStopKey => "전체 정지 키";

    public override string MinerColumn => "채굴기";
    public override string ResourcesColumn => "자원";
    public override string CargoColumn => "화물";
    public override string OreColumn => "광석";
    public override string StartButton => "시작";
    public override string DockButton => "도킹";
    public override string StopButton => "정지";
    public override string DockAllButton => "전체 도킹";
    public override string StopAllButton => "전체 정지";
    public override string CloseButton => "닫기";
    public override string MinerSetupTitle => "채굴기 설정";
    public override string SetupUsePlugin(int percent) => $"플러그인 설정 사용 ({Percent(percent)})";
    public override string ApplyButton => "적용";
    public override string CancelButton => "취소";
    public override string SetupLocked => "채굴기가 비행 중입니다. 변경 사항은 다음 출격부터 적용됩니다.";
    public override string NoMiners => "태그된 채굴기를 찾을 수 없음";
    public override string OreUnreadable => "너무 멀어 계산 불가";
    public override string Battery(string charge) => $"배터리 {charge}";
    public override string Hydrogen(string level) => $"수소 {level}";

    public override string InfoProblems => "문제";
    public override string InfoNoAntenna => "안테나 없음";
    public override string InfoNoOreDetector => "광석 탐지기 없음";
    public override string InfoDrillDirectionUnclear => "드릴 방향 불명확";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "드릴: 아래" : "드릴: 앞";
    public override string InfoNoThrust(string directions) => $"추력 없음: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "앞",
        ShipDirection.Back => "뒤",
        ShipDirection.Left => "왼쪽",
        ShipDirection.Right => "오른쪽",
        ShipDirection.Up => "위",
        _ => "아래",
    };
    public override string InfoMassSection => "질량 및 화물";
    public override string InfoShipMass => "선체 질량";
    public override string InfoFullMass => "전체 질량 (선체 + 화물 한도)";
    public override string InfoCargoLimit => "화물 한도";
    public override string InfoStorage => "저장고";
    public override string InfoThrustSection => "드릴 방향 추력";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "우주";
    public override string InfoSpaceNote => "우주: 최대 화물";
    public override string InfoGravityNote(string gravity) => $"{gravity}: 유지 가능한 전체 질량";
    public override string InfoWeakest => "최소";
    public override string InfoEnginesSection => "엔진 및 전력";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "수소 추진기" : "전기 추진기";
    public override string InfoGyroscopes => "자이로스코프";
    public override string InfoBattery => "배터리";
    public override string InfoHydrogen => "수소";
    public override string InfoOtherPower => "기타 전력";
    public override string InfoNone => "없음";
    public override string InfoPowerDraw => "소비 전력";
    public override string InfoFlightPower => "비행 전력";
    public override string InfoMiningSection => "채굴";
    public override string InfoDrills => "드릴";
    public override string InfoDrillArea => "드릴 면적";
    public override string InfoOreDetector => "광석 탐지기";
    public override string InfoLinkSection => "통신";
    public override string InfoAntenna => "안테나";
    public override string InfoPresent => "있음";
    public override string InfoNotFound => "찾을 수 없음";
    public override string InfoRegistrationGrid => "등록 그리드";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Kilowatts(supply)} 중 {Number(need, 0)}";

    public override string Ready => "준비됨";
    public override string MinerLost => "분실: 저장된 비행 없음, 도크로 비행시키세요";
    public override string WaitsForPilot => "파일럿 대기 중: Dock으로 귀환시킬 수 있습니다";
    public override string PilotInControl => "파일럿 조종 중";
    public override string UnloadWaiting => "하역 대기 중";
    public override string Undocking => "도킹 해제 중";
    public override string Turning => "회전 중";
    public override string Braking => "감속 중";
    public override string Docking => "도킹 중";
    public override string UnloadWaitingBecause(string why) => $"하역 대기 중: {why}";
    public override string Done => "완료, 도킹됨";
    public override string DoneBecause(string why) => $"완료, 도킹됨: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "표시 지점에 암석 없음",
        DoneReason.NoOreReached => "광석을 찾지 못함, 암석뿐",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "귀환 경로 찾는 중";
    public override string FindWayHomeNoSignal => "귀환 경로 찾는 중: 신호 없음";
    public override string FindWayHomeMotherMoving => "귀환 경로 찾는 중: 등록 그리드 이동 중";
    public override string FindWayHomeBlocked => "귀환 경로 찾는 중: 길이 막힘, 대기 중";
    public override string Moving(double along, double length) => $"이동 {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"귀환 {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"{minerName} 대기 중";
    public override string WaitingForOneThatWaits(string minerName) => $"{minerName} 대기 중, 상대도 대기 중";
    public override string Drilling(double depth, double length) => $"굴착 중 {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"후진 중 {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"광석에 끼임 {Whole(depth)}/{Whole(length)} m" : $"암석에 끼임 {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"준비 안 됨: {why}";
    public override string Stopped(string why) => $"정지됨: {why}";
    public override string ObstacleNamed(string name) => $"장애물 - {name}";
    public override string UnknownObject => "알 수 없는 물체";
    public override string TerrainOrObject => "지형 또는 물체";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"태그 {refusal.Tag} 그리드 2개",
        StartProblem.SeveralConnectorsLocked => "커넥터 2개 이상 잠김",
        StartProblem.NotDockedOnMother => "등록 그리드에 도킹되지 않음",
        StartProblem.NoAntenna => "안테나 없음",
        StartProblem.NoOreDetector => "광석 탐지기 없음",
        StartProblem.NoAntennaLink => "안테나 연결 없음",
        StartProblem.SomeoneInCockpit => "조종석에 누군가 있음",
        StartProblem.SteeringModeActive => "마우스 조종 활성화됨",
        StartProblem.NoFlightControls => "비행 조종 장치 없음",
        StartProblem.NoWorkingGyro => "작동하는 자이로스코프 없음",
        StartProblem.ConnectorDirectionUnclear => "커넥터 방향 불명확",
        StartProblem.NoThrustAlongPath => "경로 방향 추력 없음",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "앞쪽 추력 없음",
            ShipDirection.Back => "뒤쪽 추력 없음",
            ShipDirection.Left => "왼쪽 추력 없음",
            ShipDirection.Right => "오른쪽 추력 없음",
            ShipDirection.Up => "위쪽 추력 없음",
            _ => "아래쪽 추력 없음",
        },
        StartProblem.DrillDirectionUnclear => "드릴 방향 불명확",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "드릴이 아래를 향함",
            DrillSide.Up => "드릴이 위를 향함",
            _ => "드릴이 앞을 향함",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"전력 {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"먼저 수소 탱크를 채우세요 ({refusal.Hydrogen * 100:0}% / {HydrogenRule.Minimum * 100:0}%)"),
        StartProblem.NoOreDetected => "광석이 감지되지 않음",
        StartProblem.OreTooSteep => "광석 경사가 너무 가파름",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"비상 정지 ({emergencyKey})",
        StopReason.StopButton => "정지 버튼",
        StopReason.OffLine => "경로 이탈",
        StopReason.Rotated => "선체 회전됨",
        StopReason.TooFast => "너무 빠름",
        StopReason.WrongWay => "방향 오류",
        StopReason.MotherMoved => "등록 그리드가 움직임",
        StopReason.PilotInCockpit => "조종석에 누군가 있음",
        StopReason.TimeLimit => "시간 제한",
        StopReason.Obstacle => "장애물",
        StopReason.DisconnectFailed => "분리 실패",
        StopReason.ParkingBrakeOn => "주차 브레이크가 아직 켜져 있음",
        StopReason.SteeringModeActive => "마우스 조종 활성화됨",
        StopReason.DampenersOff => "댐퍼 꺼짐",
        StopReason.NoThrust => "추력 없음",
        StopReason.GyroLost => "작동하는 자이로스코프 없음",
        StopReason.ShipLost => "선체 분실",
        StopReason.WorldClosing => "월드 종료 중",
        StopReason.TurnFailed => "회전 실패",
        StopReason.BackOutBlocked => "후진 막힘",
        StopReason.DockingFailed => "도킹 실패",
        StopReason.Stuck => "끼임",
        StopReason.Blocked => "막힘, 조종사 개입 필요",
        StopReason.NotMovingDocked => "분리 후 움직이지 않음, 도킹됨",
        StopReason.NotMovingNotDocked => "분리 후 움직이지 않음, 도킹 안 됨",
        StopReason.HomeNoPowerDocked => "기지에 전력 없음, 도킹됨",
        StopReason.HomeNoPowerNotDocked => "기지에 전력 없음, 도킹 안 됨",
        StopReason.CannotHoldDocked => "위치 유지 불가, 도킹됨",
        StopReason.CannotHoldNotDocked => "위치 유지 불가, 도킹 안 됨",
        StopReason.ThrustersDidNotStart => "추진기 시동 실패, 도킹됨",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "채굴기끼리 서로 대기 중",
        _ => "오류 (로그 참조)",
    };
}
