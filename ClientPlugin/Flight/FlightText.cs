using System;
using ClientPlugin.Localization;

namespace ClientPlugin.Flight;

/// <summary>
/// A miner's status text: picks the words from <see cref="UiTexts"/> and keeps the numbers in range. The flight log
/// shows the same texts.
/// </summary>
internal static class FlightText
{
    private static UiTexts Texts => UiTexts.Current;

    public static string Ready => Texts.Ready;
    public static string WaitsForPilot => Texts.WaitsForPilot;
    public static string MinerLost => Texts.MinerLost;
    public static string PilotInControl => Texts.PilotInControl;
    public static string UnloadWaiting => Texts.UnloadWaiting;
    public static string Undocking => Texts.Undocking;
    public static string Turning => Texts.Turning;
    public static string Braking => Texts.Braking;
    public static string Docking => Texts.Docking;
    /// <summary>Too much cargo is what "Unload waiting" says already.</summary>
    public static string UnloadWaitingBecause(in StartRefusal refusal) => refusal.Problem == StartProblem.CargoOverMaximum
        ? Texts.UnloadWaiting
        : Texts.UnloadWaitingBecause(Texts.Describe(refusal));

    public static string Done => Texts.Done;

    public static string DoneAfter(DoneReason reason) =>
        reason == DoneReason.None ? Texts.Done : Texts.DoneBecause(Texts.Describe(reason));
    public static string FindWayHome => Texts.FindWayHome;
    public static string FindWayHomeNoSignal => Texts.FindWayHomeNoSignal;
    public static string FindWayHomeMotherMoving => Texts.FindWayHomeMotherMoving;
    public static string FindWayHomeBlocked => Texts.FindWayHomeBlocked;

    public static string WaitingFor(string minerName) => Texts.WaitingFor(minerName);

    public static string StoppedWaitingFor(string minerName) =>
        Stopped(StopReason.MinersWait, Texts.WaitingForOneThatWaits(minerName));

    /// <summary>Departure, approach and crossing a gap. In a gap the distances are along the drill line.</summary>
    public static string Travelling(double along, double length) => Texts.Moving(Within(along, length), length);

    /// <summary>The way home, to the point straight out from the dock.</summary>
    public static string Returning(double along, double length) => Texts.Returning(Within(along, length), length);

    // Drilling and backing out count from the point where drilling started.
    public static string Drilling(double depth, double length) => Texts.Drilling(Within(depth, length), length);

    public static string BackingOut(double depth, double length) => Texts.BackingOut(Within(depth, length), length);

    /// <summary>Forward drilling could not go on; shown after the ship got back.</summary>
    public static string Stuck(bool inOre, double depth, double length) => Texts.Stuck(inOre, Within(depth, length), length);

    public static string Refused(in StartRefusal refusal) =>
        refusal.Problem == StartProblem.CargoOverMaximum ? Texts.UnloadWaiting : Texts.NotReady(Texts.Describe(refusal));

    public static string Obstacle(string name) => Texts.ObstacleNamed(name);

    /// <summary>The flight is over in the dock but the drilling ended stuck: the miner is home and safe.</summary>
    public static string DockedStuck(string detail) => Texts.DoneBecause(detail);

    public static string Stopped(StopReason reason, string detail = null) => Texts.Stopped(detail ?? Describe(reason));

    public static string Describe(StopReason reason) => Texts.Describe(reason, KeySettings.EmergencyStopName);

    private static double Within(double value, double length) => Math.Clamp(value, 0, length);
}
