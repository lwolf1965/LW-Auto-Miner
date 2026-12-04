using System.Globalization;
using System;
using ClientPlugin.Flight;

namespace ClientPlugin.Localization;

/// <summary>ScreenTextTests holds these texts word for word.</summary>
internal sealed class EnglishTexts : UiTexts
{
    public override string SettingsTitle => "LW Auto Miner settings";
    public override string SettingsMinCells => "Minimum ore cells (lines and list)";
    public override string SettingsSpacing => "Line spacing, % of drill area";
    public override string SettingsStopKey => "Stop-all key";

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
    public override string OreRow(string ore, double distance, string amount) =>
        $"{ore} · {distance:0} m · {amount}";
    /// <summary>Thousands of tonnes as kt and millions as Mt, so a big deposit stays short.</summary>
    public override string OreTonnes(double tonnes) => tonnes >= 1_000_000 ? $"~{TwoDigits(tonnes / 1_000_000)} Mt"
        : tonnes >= 1000 ? $"~{TwoDigits(tonnes / 1000)} kt" : $"~{TwoDigits(tonnes)} t";
    public override string OreNotCounted => "… t";
    public override string OreUnreadable => "too far to count";
    /// <summary>Two significant digits, with a space between thousands.</summary>
    private static string TwoDigits(double value)
    {
        if (value <= 0) return "0";
        double step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
        double rounded = Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
        return rounded >= 10
            ? rounded.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ')
            : rounded.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public override string Battery(string charge) => "Battery " + charge;
    public override string Hydrogen(string level) => "Hydrogen " + level;
    public override string Percent(double percent) => $"{percent:0}%";
    public override string Cargo(double tonnes, double? max) => $"{tonnes:0} / {max?.ToString("0") ?? NoValue} t";

    public override string InfoProblems => "Problems";
    public override string InfoNoAntenna => "No antenna";
    public override string InfoNoOreDetector => "No ore detector";
    public override string InfoDrillDirectionUnclear => "Drill direction unclear";
    public override string DrillsChoice(DrillSetting setting) => "Drills: " + setting;
    public override string InfoNoThrust(string directions) => "No thrust: " + directions;
    public override string Direction(ShipDirection direction) => direction switch
    {
        ShipDirection.Forward => "Ahead",
        ShipDirection.Back => "Back",
        ShipDirection.Left => "Left",
        ShipDirection.Right => "Right",
        ShipDirection.Up => "Up",
        _ => "Down",
    };
    public override string InfoMassSection => "Mass and cargo";
    public override string InfoShipMass => "Ship mass";
    public override string InfoFullMass => "Full mass (ship + cargo limit)";
    public override string InfoCargoLimit => "Cargo limit";
    public override string InfoStorage => "Storage";
    public override string InfoThrustSection => "Thrust along drills";
    public override string InfoKilonewtons => "kN";
    public override string InfoSpace => "Space";
    public override string InfoSpaceNote => "Space: max cargo";
    public override string InfoGravityNote(string gravity) => gravity + ": total mass held";
    public override string InfoWeakest => "weakest";
    public override string InfoEnginesSection => "Engines and power";
    public override string InfoThrusters(ThrusterKind kind) =>
        kind == ThrusterKind.Hydrogen ? "Thrusters hydrogen" : "Thrusters electric";
    public override string InfoGyroscopes => "Gyroscopes";
    public override string InfoBattery => "Battery";
    public override string InfoHydrogen => "Hydrogen";
    public override string InfoOtherPower => "Other power";
    public override string InfoNone => "none";
    public override string InfoPowerDraw => "Power draw";
    public override string InfoFlightPower => "Flight power";
    public override string InfoMiningSection => "Mining";
    public override string InfoDrills => "Drills";
    public override string InfoDrillArea => "Drill area";
    public override string InfoOreDetector => "Ore detector";
    public override string InfoLinkSection => "Link";
    public override string InfoAntenna => "Antenna";
    public override string InfoPresent => "present";
    public override string InfoNotFound => "not found";
    public override string InfoMotherShip => "Mother ship";
    public override string Number(double value, int decimals) =>
        Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString("N" + decimals, CultureInfo.InvariantCulture).Replace(',', ' ');
    public override string TonnesValue(double tonnes, int decimals) => Number(tonnes, decimals) + " t";
    public override string GravityValue(double g) => g.ToString("0.00", CultureInfo.InvariantCulture) + " g";
    public override string WorkingOf(int working, int total) => $"{working} / {total}";
    public override string CountOf(string name, int count) => $"{name} × {count}";
    public override string Kilowatts(double kilowatts) => Number(kilowatts, 0) + " kW";
    public override string NeedOfSupply(double need, double supply) => $"{Number(need, 0)} of {Kilowatts(supply)}";
    public override string Metres(double metres) => Number(metres, 0) + " m";
    public override string AreaValue(double width, double height) =>
        FormattableString.Invariant($"{width:0.0} × {height:0.0} m");

    public override string Ready => "Ready";
    public override string MinerLost => "Lost: no saved flight, fly it to the dock";
    public override string PilotInControl => "Pilot in control";
    public override string UnloadWaiting => "Unload waiting";
    public override string Undocking => "Undocking";
    public override string Turning => "Turning";
    public override string Braking => "Braking";
    public override string Docking => "Docking";
    public override string UnloadWaitingBecause(string why) => "Unload waiting: " + why;
    public override string Done => "Done, docked";
    public override string DoneBecause(string why) => "Done, docked: " + why;
    public override string Describe(DoneReason reason) => reason switch
        {
            DoneReason.NoRockAtMarker => "no rock at the marker",
            DoneReason.NoOreReached => "no ore found, only rock",
            _ => Describe(new StartRefusal(StartProblem.NoOreDetected))
        };
    public override string FindWayHome => "Find way home";
    public override string FindWayHomeNoSignal => "Find way home: no signal";
    public override string FindWayHomeMotherMoving => "Find way home: mother moving";
    public override string FindWayHomeBlocked => "Find way home: way blocked, waiting";
    public override string Moving(double along, double length) => $"Moving {along:0} / {length:0} m";
    public override string Returning(double along, double length) => $"Returning {along:0} / {length:0} m";
    public override string WaitingFor(string minerName) => "Waiting for " + minerName;
    public override string WaitingForOneThatWaits(string minerName) => $"waiting for {minerName}, which waits too";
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
        StartProblem.TwoGridsWithTag => "two grids tagged " + refusal.Tag,
        StartProblem.NoMotherTag => "no mother ship tag",
        StartProblem.SeveralConnectorsLocked => "more than one connector locked",
        StartProblem.NotDockedOnMother => "not docked on mother ship",
        StartProblem.NoAntenna => "no antenna",
        StartProblem.NoOreDetector => "no ore detector",
        StartProblem.NoAntennaLink => "no antenna link",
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
        StartProblem.DrillsPointOtherWay => "drills point " + refusal.Drills,
        StartProblem.LowPower => FormattableString.Invariant(
            $"power {refusal.Power?.Supply:0}/{refusal.Power?.Need:0} kW"),
        StartProblem.LowHydrogen => FormattableString.Invariant(
            $"Fill the hydrogen tanks first ({refusal.Hydrogen * 100:0}% of {HydrogenRule.Minimum * 100:0}%)"),
        StartProblem.NoOreDetected => "no ore detected",
        StartProblem.OreTooSteep => "ore too steep",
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
        StopReason.NotMovingDocked => "not moving after undock, docked",
        StopReason.NotMovingNotDocked => "not moving after undock, not docked",
        StopReason.HomeNoPowerDocked => "home has no power, docked",
        StopReason.HomeNoPowerNotDocked => "home has no power, not docked",
        StopReason.CannotHoldDocked => "cannot hold position, docked",
        StopReason.CannotHoldNotDocked => "cannot hold position, not docked",
        StopReason.ThrustersDidNotStart => "thrusters did not start, docked",
        // Shown with the other miner's name, see WaitingForOneThatWaits.
        StopReason.MinersWait => "miners wait for each other",
        _ => "error (see log)",
    };
}
