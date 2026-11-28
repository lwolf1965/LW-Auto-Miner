using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>ScreenTextTests holds these texts word for word.</summary>
internal sealed class EnglishTexts : UiTexts
{
    public override string MinerColumn => "Miner";
    public override string ResourcesColumn => "Resources";
    public override string CargoColumn => "Cargo";
    public override string OreColumn => "Ore";
    public override string StartButton => "Start";
    public override string DockButton => "Dock";
    public override string StopButton => "Stop";
    public override string DockAllButton => "Dock all";
    public override string StopAllButton => "Stop all";
    public override string CloseButton => "Close";
    public override string NoMiners => "No tagged miners found";
    public override string Battery(string charge) => "Battery " + charge;
    public override string Hydrogen(string level) => "Hydrogen " + level;
    public override string Percent(double percent) => $"{percent:0}%";
    public override string Cargo(double tonnes, double? max) => $"{tonnes:0} / {max?.ToString("0") ?? NoValue} t";

    public override string Ready => "Ready";
    public override string UnloadWaiting => "Unload waiting";
    public override string Undocking => "Undocking";
    public override string Turning => "Turning";
    public override string Braking => "Braking";
    public override string Docking => "Docking";
    public override string UnloadWaitingBecause(string why) => "Unload waiting: " + why;
    public override string Done => "Done, docked";
    public override string DoneBecause(string why) => "Done, docked: " + why;
    public override string Describe(DoneReason reason) => reason == DoneReason.NoRockAtMarker
        ? "no rock at the marker"
        : Describe(new StartRefusal(StartProblem.NoOreDetected));
    public override string FindWayHome => "Find way home";
    public override string FindWayHomeNoSignal => "Find way home: no signal";
    public override string FindWayHomeMotherMoving => "Find way home: mother moving";
    public override string Moving(double along, double length) => $"Moving {along:0} / {length:0} m";
    public override string Returning(double along, double length) => $"Returning {along:0} / {length:0} m";
    public override string Drilling(double depth, double length) => $"Drilling {depth:0}/{length:0} m";
    public override string BackingOut(double depth, double length) => $"Backing out {depth:0}/{length:0} m";
    public override string Stuck(bool inOre, double depth, double length) =>
        inOre ? $"stuck in ore {depth:0}/{length:0} m" : $"stuck in rock {depth:0}/{length:0} m";

    public override string NotReady(string why) => "Not ready: " + why;
    public override string Stopped(string why) => "Stopped: " + why;
    public override string ObstacleNamed(string name) => "obstacle - " + name;
    public override string UnknownObject => "unknown object";
    public override string TerrainOrObject => "terrain or object";

    public override string Describe(StartRefusal refusal) => refusal.Problem switch
    {
        StartProblem.OnlyFirstMiner => "only [M1] in test 1",
        StartProblem.TwoGridsWithTag => "two grids tagged [M1]",
        StartProblem.NoMotherTag => "no mother ship tag",
        StartProblem.SeveralMothers => "more than one mother ship",
        StartProblem.SeveralConnectorsLocked => "more than one connector locked",
        StartProblem.NotDockedOnMother => "not docked on mother ship",
        StartProblem.SomeoneInCockpit => "someone in cockpit",
        StartProblem.SteeringModeActive => "mouse-aim steering active",
        StartProblem.NoFlightControls => "no flight controls",
        StartProblem.NoWorkingGyro => "no working gyroscope",
        StartProblem.ConnectorDirectionUnclear => "connector direction unclear",
        StartProblem.NoThrustAlongPath => "no thrust along the path",
        StartProblem.MissingThrust => refusal.Missing switch
        {
            ShipDirection.Forward => "no thrust forward",
            ShipDirection.Back => "no thrust back",
            ShipDirection.Left => "no thrust left",
            ShipDirection.Right => "no thrust right",
            ShipDirection.Up => "no thrust up",
            _ => "no thrust down",
        },
        StartProblem.DrillDirectionUnclear => "drill direction unclear",
        StartProblem.NoOreDetected => "no ore detected",
        _ => UnloadWaiting,
    };

    public override string Describe(StopReason reason, string emergencyKey) => reason switch
    {
        StopReason.Emergency => "emergency stop (" + emergencyKey + ")",
        StopReason.StopButton => "stop button",
        StopReason.OffLine => "off the line",
        StopReason.Rotated => "ship rotated",
        StopReason.TooFast => "too fast",
        StopReason.WrongWay => "wrong direction",
        StopReason.MotherMoved => "mother ship moved",
        StopReason.PilotInCockpit => "someone in cockpit",
        StopReason.TimeLimit => "time limit",
        StopReason.Obstacle => "obstacle",
        StopReason.DisconnectFailed => "disconnect failed",
        StopReason.ParkingBrakeOn => "parking brake still on",
        StopReason.SteeringModeActive => "mouse-aim steering active",
        StopReason.DampenersOff => "dampeners off",
        StopReason.NoThrust => "no thrust",
        StopReason.GyroLost => "no working gyroscope",
        StopReason.ShipLost => "ship lost",
        StopReason.WorldClosing => "world is closing",
        StopReason.TurnFailed => "turn failed",
        StopReason.BackOutBlocked => "back out blocked",
        StopReason.DockingFailed => "docking failed",
        StopReason.Stuck => "stuck",
        _ => "error (see log)",
    };
}
