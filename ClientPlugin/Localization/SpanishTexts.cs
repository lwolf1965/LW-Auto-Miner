using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>
/// The texts for the game language "es". Written by Claude, not yet reviewed by a native speaker. The English texts
/// are the reference (ScreenTextTests); LocaleTests checks that every text is filled and keeps its values.
/// </summary>
internal sealed class SpanishTexts : UiTexts
{
    public override string Code => "es";
    protected override NumberStyle Numbers => NumberStyle.Spaced;
    public override string Percent(double percent) => $"{Whole(percent)} %";

    public override string SettingsTitle => "Ajustes de LW Auto Miner";
    public override string SettingsMinCells => "Mínimo de celdas de mineral (líneas y lista)";
    public override string SettingsSpacing => "Separación de líneas, % del área del taladro";
    public override string SettingsStopKey => "Tecla de detener todo";

    public override string MinerColumn => "Minero";
    public override string ResourcesColumn => "Recursos";
    public override string CargoColumn => "Carga";
    public override string OreColumn => "Mineral";
    public override string StartButton => "Iniciar";
    public override string DockButton => "Acoplar";
    public override string StopButton => "Detener";
    public override string DockAllButton => "Acoplar todos";
    public override string StopAllButton => "Detener todos";
    public override string CloseButton => "Cerrar";
    public override string MinerSetupTitle => "Ajustes del minero";
    public override string SetupUsePlugin(int percent) => $"Usar el ajuste del plugin ({Percent(percent)})";
    public override string ApplyButton => "Aplicar";
    public override string CancelButton => "Cancelar";
    public override string SetupLocked => "El minero está volando: los cambios valen para su próximo viaje.";
    public override string NoMiners => "No se encontraron mineros con etiqueta";
    public override string OreUnreadable => "demasiado lejos para contar";
    public override string Battery(string charge) => $"Batería {charge}";
    public override string Hydrogen(string level) => $"Hidrógeno {level}";

    public override string InfoProblems => "Problemas";
    public override string InfoNoAntenna => "Sin antena";
    public override string InfoNoOreDetector => "Sin detector de mineral";
    public override string InfoDrillDirectionUnclear => "Dirección de los taladros poco clara";
    public override string DrillsChoice(DrillSetting setting) =>
        setting == DrillSetting.Down ? "Taladros: abajo" : "Taladros: adelante";
    public override string InfoNoThrust(string directions) => $"Sin empuje: {directions}";
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Adelante",
        ShipDirection.Back => "Atrás",
        ShipDirection.Left => "Izquierda",
        ShipDirection.Right => "Derecha",
        ShipDirection.Up => "Arriba",
        _ => "Abajo",
    };
    public override string InfoMassSection => "Masa y carga";
    public override string InfoShipMass => "Masa de la nave";
    public override string InfoFullMass => "Masa total (nave + límite de carga)";
    public override string InfoCargoLimit => "Límite de carga";
    public override string InfoStorage => "Almacén";
    public override string InfoThrustSection => "Empuje a lo largo de los taladros";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Espacio";
    public override string InfoSpaceNote => "Espacio: carga máxima";
    public override string InfoGravityNote(string gravity) => $"{gravity}: masa total sostenida";
    public override string InfoWeakest => "el más débil";
    public override string InfoEnginesSection => "Motores y energía";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Propulsores de hidrógeno" : "Propulsores eléctricos";
    public override string InfoGyroscopes => "Giroscopios";
    public override string InfoBattery => "Batería";
    public override string InfoHydrogen => "Hidrógeno";
    public override string InfoOtherPower => "Otra energía";
    public override string InfoNone => "ninguno";
    public override string InfoPowerDraw => "Consumo";
    public override string InfoFlightPower => "Potencia de vuelo";
    public override string InfoMiningSection => "Minería";
    public override string InfoDrills => "Taladros";
    public override string InfoDrillArea => "Área de taladros";
    public override string InfoOreDetector => "Detector de mineral";
    public override string InfoLinkSection => "Enlace";
    public override string InfoAntenna => "Antena";
    public override string InfoPresent => "presente";
    public override string InfoNotFound => "no encontrada";
    public override string InfoRegistrationGrid => "Grid de registro";
    public override string NeedOfSupply(double need, double supply) =>
        $"{Number(need, 0)} de {Kilowatts(supply)}";

    public override string Ready => "Listo";
    public override string MinerLost => "Perdido: sin vuelo guardado, llévelo al muelle";
    public override string WaitsForPilot => "Espera al piloto: Dock lo lleva a casa";
    public override string PilotInControl => "Piloto al mando";
    public override string UnloadWaiting => "Esperando descarga";
    public override string Undocking => "Desacoplando";
    public override string Turning => "Girando";
    public override string Braking => "Frenando";
    public override string Docking => "Acoplando";
    public override string UnloadWaitingBecause(string why) => $"Esperando descarga: {why}";
    public override string Done => "Terminado, acoplado";
    public override string DoneBecause(string why) => $"Terminado, acoplado: {why}";
    public override string Describe(DoneReason reason) => reason switch
    {
        DoneReason.NoRockAtMarker => "no hay roca en la marca",
        DoneReason.NoOreReached => "no se encontró mineral, solo roca",
        _ => Describe(new StartRefusal(StartProblem.NoOreDetected)),
    };
    public override string FindWayHome => "Buscando el camino a casa";
    public override string FindWayHomeNoSignal => "Buscando el camino a casa: sin señal";
    public override string FindWayHomeMotherMoving => "Buscando el camino a casa: el grid de registro se mueve";
    public override string FindWayHomeBlocked => "Buscando el camino a casa: camino bloqueado, esperando";
    public override string Moving(double along, double length) => $"Avanzando {Whole(along)} / {Whole(length)} m";
    public override string Returning(double along, double length) => $"Regresando {Whole(along)} / {Whole(length)} m";
    public override string WaitingFor(string minerName) => $"Espera a {minerName}";
    public override string WaitingForOneThatWaits(string minerName) => $"espera a {minerName}, que también espera";
    public override string Drilling(double depth, double length) => $"Perforando {Whole(depth)}/{Whole(length)} m";
    public override string BackingOut(double depth, double length) => $"Retrocediendo {Whole(depth)}/{Whole(length)} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"atascado en el mineral {Whole(depth)}/{Whole(length)} m" : $"atascado en la roca {Whole(depth)}/{Whole(length)} m";

    public override string NotReady(string why) => $"No está listo: {why}";
    public override string Stopped(string why) => $"Detenido: {why}";
    public override string ObstacleNamed(string name) => $"obstáculo - {name}";
    public override string UnknownObject => "objeto desconocido";
    public override string TerrainOrObject => "terreno u objeto";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.TwoGridsWithTag => $"dos estructuras con la etiqueta {refusal.Tag}",
        StartProblem.SeveralConnectorsLocked => "más de un conector bloqueado",
        StartProblem.NotDockedOnMother => "no acoplado al grid de registro",
        StartProblem.NoAntenna => "sin antena",
        StartProblem.NoOreDetector => "sin detector de mineral",
        StartProblem.NoAntennaLink => "sin enlace de antena",
        StartProblem.SomeoneInCockpit => "hay alguien en la cabina",
        StartProblem.SteeringModeActive => "control con el ratón activo",
        StartProblem.NoFlightControls => "sin controles de vuelo",
        StartProblem.NoWorkingGyro => "sin giroscopio funcional",
        StartProblem.ConnectorDirectionUnclear => "dirección del conector poco clara",
        StartProblem.NoThrustAlongPath => "sin empuje a lo largo de la trayectoria",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "sin empuje hacia adelante",
            ShipDirection.Back => "sin empuje hacia atrás",
            ShipDirection.Left => "sin empuje hacia la izquierda",
            ShipDirection.Right => "sin empuje hacia la derecha",
            ShipDirection.Up => "sin empuje hacia arriba",
            _ => "sin empuje hacia abajo",
        },
        StartProblem.DrillDirectionUnclear => "dirección de los taladros poco clara",
        StartProblem.DrillsPointOtherWay => refusal.Drills switch
        {
            DrillSide.Down => "los taladros apuntan hacia abajo",
            DrillSide.Up => "los taladros apuntan hacia arriba",
            _ => "los taladros apuntan hacia adelante",
        },
        StartProblem.LowPower => FormattableString.Invariant(
            $"potencia {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Llene primero los tanques de hidrógeno ({refusal.Hydrogen * 100:0} % de {HydrogenRule.Minimum * 100:0} %)"),
        StartProblem.NoOreDetected => "no se detecta mineral",
        StartProblem.OreTooSteep => "mineral demasiado inclinado",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => $"parada de emergencia ({emergencyKey})",
        StopReason.StopButton => "botón de parada",
        StopReason.OffLine => "fuera de la línea",
        StopReason.Rotated => "nave girada",
        StopReason.TooFast => "demasiado rápido",
        StopReason.WrongWay => "dirección equivocada",
        StopReason.MotherMoved => "el grid de registro se movió",
        StopReason.PilotInCockpit => "hay alguien en la cabina",
        StopReason.TimeLimit => "límite de tiempo",
        StopReason.Obstacle => "obstáculo",
        StopReason.DisconnectFailed => "falló el desacoplamiento",
        StopReason.ParkingBrakeOn => "freno de estacionamiento aún puesto",
        StopReason.SteeringModeActive => "control con el ratón activo",
        StopReason.DampenersOff => "amortiguadores apagados",
        StopReason.NoThrust => "sin empuje",
        StopReason.GyroLost => "sin giroscopio funcional",
        StopReason.ShipLost => "nave perdida",
        StopReason.WorldClosing => "el mundo se está cerrando",
        StopReason.TurnFailed => "falló el giro",
        StopReason.BackOutBlocked => "retroceso bloqueado",
        StopReason.DockingFailed => "falló el acoplamiento",
        StopReason.Stuck => "atascado",
        StopReason.Blocked => "bloqueado, se necesita intervención del piloto",
        StopReason.NotMovingDocked => "no se mueve tras desacoplar, acoplado",
        StopReason.NotMovingNotDocked => "no se mueve tras desacoplar, no acoplado",
        StopReason.HomeNoPowerDocked => "la base no tiene energía, acoplado",
        StopReason.HomeNoPowerNotDocked => "la base no tiene energía, no acoplado",
        StopReason.CannotHoldDocked => "no mantiene la posición, acoplado",
        StopReason.CannotHoldNotDocked => "no mantiene la posición, no acoplado",
        StopReason.ThrustersDidNotStart => "los propulsores no arrancaron, acoplado",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "los mineros se esperan entre sí",
        _ => "error (ver registro)",
    };
}
