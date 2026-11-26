namespace ClientPlugin.Flight;

/// <summary>All texts the player sees for a miner's state.</summary>
internal static class FlightText
{
    public const string Ready = "Ready";
    public const string UnloadWaiting = "Unload waiting";
    // The numbers are the steps of the MiningScenario (Lone: progress counts the steps).
    public const string Undocking = "1/4 Undocking";
    public const string Turning = "2/4 Turning";
    public const string Braking = "4/4 Braking";
    public const string Done = "Done, holding";

    public static string NotReady(string reason) => "Not ready: " + reason;

    public static string Departing(double along, double length) => "1/4 " + Moving(along, length);

    public static string Approaching(double along, double length) => "3/4 " + Moving(along, length);

    private static string Moving(double along, double length) =>
        $"Moving {System.Math.Clamp(along, 0, length):0} / {length:0} m";

    public static string Stopped(StopReason reason, string detail = null) => "Stopped: " + (detail ?? Describe(reason));

    public static string Describe(StopReason reason) => reason switch
    {
        StopReason.Emergency => "emergency stop (" + KeySettings.EmergencyStopName + ")",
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
        StopReason.WorldSaving => "world is saving",
        StopReason.WorldClosing => "world is closing",
        StopReason.TurnFailed => "turn failed",
        _ => "error (see log)",
    };
}
