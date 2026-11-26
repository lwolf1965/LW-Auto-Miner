namespace ClientPlugin.Flight;

/// <summary>
/// The scenario of this development step (Lone): leave the dock, turn the nose to the ore marker, fly there, stop
/// before the rock and hold. The status counts its steps. Alpha: the miner starts from open space, not from a hangar.
/// </summary>
internal static class MiningScenario
{
    public const int Steps = 4; // 1 undock and move out, 2 turn, 3 fly, 4 brake and hold

    /// <summary>Step 1: straight out of the dock (distance by Lone).</summary>
    public static readonly LegProfile Departure = new(Length: 20, SpeedCap: 2, AbortSpeed: 2.5);

    /// <summary>Step 3: speed chosen by Lone; the game does no collision damage below 20 m/s (Lone).</summary>
    public const double ApproachSpeedCap = 10;
    public const double ApproachAbortSpeed = 12;

    /// <summary>Stop this far before the first rock the rays find, measured from the front of the ship box (Lone).</summary>
    public const double RockStandOff = 10;

    /// <summary>The rays look this far beyond braking distance plus stand-off, so the braking curve can follow a new stop point.</summary>
    public const double RockLookAhead = 30;

    public static LegProfile Approach(double length) => new(length, ApproachSpeedCap, ApproachAbortSpeed);
}
