using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "pt-BR". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class PortugueseBrazilTexts : UiTexts
{
    public override string Code => "pt-BR";
    protected override NumberStyle Numbers => NumberStyle.European;

    public override string SettingsTitle => "Configurações do LW Auto Miner";
    public override string SettingsMinCells => "Mínimo de células de minério (linhas e lista)";
    public override string SettingsSpacing => "Espaçamento das linhas, % da área das brocas";
    public override string SettingsStopKey => "Tecla de parar tudo";

    public override string MinerColumn => "Minerador";
    public override string ResourcesColumn => "Recursos";
    public override string CargoColumn => "Carga";
    public override string OreColumn => "Minério";
    public override string StartButton => "Iniciar";
    public override string DockButton => "Acoplar";
    public override string StopButton => "Parar";
    public override string DockAllButton => "Acoplar todos";
    public override string StopAllButton => "Parar todos";
    public override string CloseButton => "Fechar";
    public override string MinerSetupTitle => "Configurações do minerador";
    public override string SetupUsePlugin(int percent) => $"Usar a configuração do plugin ({Percent(percent)})";
    public override string ApplyButton => "Aplicar";
    public override string CancelButton => "Cancelar";
    public override string SetupLocked => "O minerador está voando: as alterações valem para a próxima viagem.";
    public override string NoMiners => "Nenhum minerador com tag encontrado";
    public override string OreUnreadable => "longe demais para contar";
    public override string Battery(string charge) => $"Bateria {charge}";
    public override string Hydrogen(string level) => $"Hidrogênio {level}";

    public override string InfoProblems => "Problemas";
    public override string InfoNoAntenna => "Sem antena";
    public override string InfoNoOreDetector => "Sem detector de minério";
    public override string InfoDrillDirectionUnclear => "Direção das brocas incerta";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Brocas: baixo" : "Brocas: frente";
    public override string InfoNoThrust(string directions) => $"Sem empuxo: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Frente",
        ShipDirection.Back => "Trás",
        ShipDirection.Left => "Esquerda",
        ShipDirection.Right => "Direita",
        ShipDirection.Up => "Cima",
        _ => "Baixo",
    };
    public override string InfoMassSection => "Massa e carga";
    public override string InfoShipMass => "Massa da nave";
    public override string InfoFullMass => "Massa total (nave + limite de carga)";
    public override string InfoCargoLimit => "Limite de carga";
    public override string InfoStorage => "Armazenamento";
    public override string InfoThrustSection => "Empuxo ao longo das brocas";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Espaço";
    public override string InfoSpaceNote => "Espaço: carga máxima";
    public override string InfoGravityNote(string gravity) => $"{gravity}: massa total sustentada";
    public override string InfoWeakest => "o mais fraco";
    public override string InfoEnginesSection => "Motores e energia";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Propulsores de hidrogênio" : "Propulsores elétricos";
    public override string InfoGyroscopes => "Giroscópios";
    public override string InfoBattery => "Bateria";
    public override string InfoHydrogen => "Hidrogênio";
    public override string InfoOtherPower => "Outra energia";
    public override string InfoNone => "nenhum";
    public override string InfoPowerDraw => "Consumo";
    public override string InfoFlightPower => "Potência de voo";
    public override string InfoMiningSection => "Mineração";
    public override string InfoDrills => "Brocas";
    public override string InfoDrillArea => "Área das brocas";
    public override string InfoOreDetector => "Detector de minério";
    public override string InfoLinkSection => "Conexão";
    public override string InfoAntenna => "Antena";
    public override string InfoPresent => "presente";
    public override string InfoNotFound => "não encontrada";
    public override string InfoRegistrationGrid => "Grid de registro";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} de {Kilowatts(supply)}";

    public override string Ready => "Pronto";
    public override string MinerLost => "Perdido: sem voo salvo, leve-o até a doca";
    public override string WaitsForPilot => "Aguarda o piloto: Dock o leva para casa";
    public override string PilotInControl => "Piloto no controle";
    public override string UnloadWaiting => "Aguardando descarga";
    public override string Undocking => "Desacoplando";
    public override string Turning => "Girando";
    public override string Braking => "Freando";
    public override string Docking => "Acoplando";
    public override string UnloadWaitingBecause(string why) => $"Aguardando descarga: {why}";
    public override string Done => "Concluído, acoplado";
    public override string DoneBecause(string why) => $"Concluído, acoplado: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "sem rocha na marca",
        DoneReason.NoOreReached => "nenhum minério encontrado, só rocha",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Procurando o caminho de volta";
    public override string FindWayHomeNoSignal => "Procurando o caminho de volta: sem sinal";
    public override string FindWayHomeMotherMoving => "Procurando o caminho de volta: grid de registro em movimento";
    public override string FindWayHomeBlocked => "Procurando o caminho de volta: caminho bloqueado, aguardando";
    public override string Moving(double along, double length) => $"Movendo {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Retornando {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Aguarda {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"aguarda {minerName}, que também aguarda";
    public override string Drilling(double depth, double length) => $"Perfurando {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Recuando {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"preso no minério {Whole(depth)}/{Whole(length)} m" : $"preso na rocha {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"Não está pronto: {why}";
    public override string Stopped(string why) => $"Parado: {why}";
    public override string ObstacleNamed(string name) => $"obstáculo - {name}";
    public override string UnknownObject => "objeto desconhecido";
    public override string TerrainOrObject => "terreno ou objeto";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"duas estruturas com a tag {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "mais de um conector travado",
        StartProblem.NotDockedOnMother => "não acoplado ao grid de registro",
        StartProblem.NoAntenna => "sem antena",
        StartProblem.NoOreDetector => "sem detector de minério",
        StartProblem.NoAntennaLink => "sem conexão de antena",
        StartProblem.SomeoneInCockpit => "alguém na cabine",
        StartProblem.SteeringModeActive => "controle pelo mouse ativo",
        StartProblem.NoFlightControls => "sem controles de voo",
        StartProblem.NoWorkingGyro => "sem giroscópio funcionando",
        StartProblem.ConnectorDirectionUnclear => "direção do conector incerta",
        StartProblem.NoThrustAlongPath => "sem empuxo ao longo do trajeto",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "sem empuxo para frente",
            ShipDirection.Back => "sem empuxo para trás",
            ShipDirection.Left => "sem empuxo para a esquerda",
            ShipDirection.Right => "sem empuxo para a direita",
            ShipDirection.Up => "sem empuxo para cima",
            _ => "sem empuxo para baixo",
        },
        StartProblem.DrillDirectionUnclear => "direção das brocas incerta",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "brocas apontam para baixo",
            DrillSide.Up => "brocas apontam para cima",
            _ => "brocas apontam para frente",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"potência {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Encha primeiro os tanques de hidrogênio ({refusal.Hydrogen * 100:0}% de {HydrogenRule.Minimum * 100:0}%)"),
        StartProblem.NoOreDetected => "nenhum minério detectado",
        StartProblem.OreTooSteep => "minério muito inclinado",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"parada de emergência ({emergencyKey})",
        StopReason.StopButton => "botão de parar",
        StopReason.OffLine => "fora da linha",
        StopReason.Rotated => "nave girada",
        StopReason.TooFast => "rápido demais",
        StopReason.WrongWay => "direção errada",
        StopReason.MotherMoved => "grid de registro se moveu",
        StopReason.PilotInCockpit => "alguém na cabine",
        StopReason.TimeLimit => "limite de tempo",
        StopReason.Obstacle => "obstáculo",
        StopReason.DisconnectFailed => "falha ao desacoplar",
        StopReason.ParkingBrakeOn => "freio de estacionamento ainda ativado",
        StopReason.SteeringModeActive => "controle pelo mouse ativo",
        StopReason.DampenersOff => "amortecedores desligados",
        StopReason.NoThrust => "sem empuxo",
        StopReason.GyroLost => "sem giroscópio funcionando",
        StopReason.ShipLost => "nave perdida",
        StopReason.WorldClosing => "o mundo está fechando",
        StopReason.TurnFailed => "falha ao girar",
        StopReason.BackOutBlocked => "recuo bloqueado",
        StopReason.DockingFailed => "falha ao acoplar",
        StopReason.Stuck => "preso",
        StopReason.Blocked => "bloqueado, requer intervenção do piloto",
        StopReason.NotMovingDocked => "não se move após desacoplar, acoplado",
        StopReason.NotMovingNotDocked => "não se move após desacoplar, não acoplado",
        StopReason.HomeNoPowerDocked => "a base está sem energia, acoplado",
        StopReason.HomeNoPowerNotDocked => "a base está sem energia, não acoplado",
        StopReason.CannotHoldDocked => "não mantém a posição, acoplado",
        StopReason.CannotHoldNotDocked => "não mantém a posição, não acoplado",
        StopReason.ThrustersDidNotStart => "propulsores não ligaram, acoplado",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "os mineradores esperam um ao outro",
        _ => "erro (veja o log)",
    };
}
