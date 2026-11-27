namespace ClientPlugin.Flight;

/// <summary>
/// Leave the dock, turn to the ore marker, fly there, stop before the rock, drill to the far side of the ore box, back
/// out, fly home, dock, and after a full load wait for unloading and go again. Alpha: starts from open space, not from
/// a hangar.
/// </summary>
internal static class MiningScenario
{
    /// <summary>Straight out of the dock.</summary>
    public static readonly LegProfile Departure = new(Length: 20, SpeedCap: 2, AbortSpeed: 2.5);

    /// <summary>The game does no collision damage below 20 m/s.</summary>
    public const double ApproachSpeedCap = 10;
    public const double ApproachAbortSpeed = 12;

    /// <summary>Stop this far before the first rock, from the front of the ship box.</summary>
    public const double RockStandOff = 10;

    /// <summary>The rays look this far beyond braking distance plus stand-off, so the braking curve can follow a new stop point.</summary>
    public const double RockLookAhead = 30;

    // TEST RULE to shorten tests, to be removed: see <see cref="TestRestartRule"/>.
    /// <summary>Off: only a full-cargo trip repeats, after ore and stone are unloaded.</summary>
    public static readonly bool TestRestart = true;
    public const double TestRestartFreeTonnes = 10;
    public const double TestRestartStillSeconds = 10;

    /// <summary>The mother ship counts as stopped after this long below the speed limit.</summary>
    public const double MotherStillSeconds = 5;

    // The way home (turn, then nose first) and back into the dock the way out. First values.
    /// <summary>Closer than this to the point straight out from the dock, there is no turn and no flight to it.</summary>
    public const double HomeSkipDistance = 3;
    /// <summary>The connector this close to the dock line needs no line-up.</summary>
    public const double LineUpTolerance = 0.1;
    public const double DockSpeedCap = 0.5;
    public const double DockAbortSpeed = 1.5;
    /// <summary>This close to the dock point the connector is asked to connect on every step.</summary>
    public const double ConnectTryDistance = 1;
    /// <summary>At the dock point without a connection: after this long the game's connector pull is asked.</summary>
    public const double MagnetAfter = 2;
    /// <summary>No connection after this long at the dock point: docking failed.</summary>
    public const double CaptureSeconds = 15;

    public static LegProfile LineUp(double length) => new(length, DockSpeedCap, DockAbortSpeed);

    public static LegProfile Docking(double length) => new(length, DockSpeedCap, DockAbortSpeed,
        System.Math.Max(120, 2 * length / DockSpeedCap + 60));

    public static LegProfile Approach(double length) => new(length, ApproachSpeedCap, ApproachAbortSpeed);

    // Drilling: straight on from where the approach stopped to the far side of the ore box.
    // Remove rock; collect while there is ore ahead.
    /// <summary>Both drill modes.</summary>
    public const double DrillSpeedCap = 1;
    /// <summary>Going back and in an escape.</summary>
    public const double BackOutSpeedCap = 0.5;
    /// <summary>Faster than this in rock stops the flight.</summary>
    public const double DrillAbortSpeed = 3;
    /// <summary>How far ahead of the remove cuts the data is checked for ore.</summary>
    public const double OreLookAhead = 2;
    /// <summary>Not tuned. A stall is caught much sooner by the no-progress rule.</summary>
    public const double DrillTimeLimit = 300;

    // Open space between rocks: travel on to the next rock. First values, not tuned.
    /// <summary>
    /// No rock in the path this far ahead of the ship's front; a shorter gap is drilled through. Must be more than <see
    /// cref="RockStandOff"/>, or the travel would end where it starts.
    /// </summary>
    public const double GapLookAhead = RockStandOff + 2;
    /// <summary>The path is this much wider than the ship box on every side.</summary>
    public const double GapSideMargin = 0.5;
    public const double GapCheckInterval = 0.5; // s
    public const int GapLooks = 2;              // in a row
    /// <summary>At drilling speed this far, so that the whole ship (8 m long) is out before it speeds up.</summary>
    public const double GapSlowDistance = 9;

    /// <summary>As fast as the approach.</summary>
    public static LegProfile GapTravel(double length) => new(length, ApproachSpeedCap, ApproachAbortSpeed,
        System.Math.Max(DrillTimeLimit, 2 * length / DrillSpeedCap + 60));

    // Loose items: slow down to this and pass; a slow ship pushes them away.
    public const double LoosePassSpeed = 5;
    /// <summary>The limit holds until the ship is this far beyond where the item was seen.</summary>
    public const double LoosePassMargin = 8;

    // The escapes. Both start by backing off.
    public const double BackOffDistance = 2;
    /// <summary>An escape is meant to get this far past the stuck spot.</summary>
    public const double PastStuck = 3;
    /// <summary>A stall less than this beyond the first stall of a spot is at the same spot.</summary>
    public const double SameSpot = 1;

    // Room around the ship and getting free on the way back. First values, not tuned.
    public const double ClearanceRange = 3;          // m beyond a side face that the rays look
    public const double TightRoom = 0.3;             // m; less room than this is a tight side
    public const double CentreDifference = 0.3;      // m; the other side needs this much more
    public const double CentreMaxShift = 0.5;        // m, one move
    public const double LineShiftMax = 1;            // m, all moves of the drill line together
    public const double RoomLogInterval = 1;         // s
    // The wiggle: full input, ended by time or speed.
    public const double WiggleSideSeconds = 1;
    public const double WiggleSideSpeed = 0.3;       // m/s
    public const double WiggleBackSeconds = 1.5;
    public const double WiggleBackSpeed = 0.5;       // m/s
    public const double WiggleStopSeconds = 4;       // at most, to stand again

    // Fast back out: the collect part slowly, then lined up, fast through the removed part.
    public const double FastBackSpeedCap = 5; // m/s, first value
    public const double FastBackAbortSpeed = 6.5;    // faster than this stops the flight
    public const double AlignedOffLine = 0.2;        // m, at most
    public const double AlignedTurned = 0.5;         // degrees from the drill start rotation, at most
    /// <summary>The turn straight may take this long; then the miner goes on slowly.</summary>
    public const double LineUpSeconds = 10;
    /// <summary>Still off the line after turning: backing this much further, slowly, brings the ship onto it.</summary>
    public const double LineUpBack = 4;              // m
    /// <summary>A way shorter than this is not worth lining up for.</summary>
    public const double FastBackShortest = 10;       // m

    public static LegProfile FastBack(double length) => new(length, FastBackSpeedCap, FastBackAbortSpeed,
        System.Math.Max(DrillTimeLimit, 2 * length / BackOutSpeedCap + 60));

    // Rays when stuck or blocked (log only).
    public const double ScanBackSpacing = 0.5;       // m between the rays that look back
    public const int ScanSideAlong = 9;              // rays along the ship, per side
    public const int ScanSideAcross = 5;             // rays across, edges included
    public const double FastRayInterval = 1;         // s, the rays in the flight direction on the fast way back

    // The nose circle: how ore is collected, and the first escape. First guesses except the angle.
    public const double CircleDegrees = 10;
    public const double CircleTurnSeconds = 12;      // one time round
    public const double CircleOpenSeconds = 3;       // from straight to the full angle
    public const double CircleForwardSpeed = 0.15;   // m/s
    /// <summary>Collect goes back to remove after one full turn without ore ahead.</summary>
    public const double CircleClearSeconds = CircleTurnSeconds;
    public const double CircleBackSpeed = 0.2;       // m/s, at most, back to the line
    public const double CircleAcceleration = 0.5;    // m/s2, at most
    public const double CircleGain = 2;              // 1/s: gyroscope turn rate per radian of error
    /// <summary>The circle gives up when it gains less than 0.1 m in one time round.</summary>
    public const double CircleNoProgressSeconds = CircleTurnSeconds;
    public const double CircleTimeLimit = 120;
    /// <summary>Reaching these during the circle is stuck (a straight stretch allows 0.3 m and 3 degrees).</summary>
    public const double CircleMaxOffLine = 1;
    public const double CircleMaxTurned = 25;        // degrees from the drill start rotation
    public const double StraightenDegrees = 1.5;     // straight enough to drill on
    public const double StraightenSeconds = 6;       // then drill on anyway
    public const int CircleTries = 1;

    // Last resort: back off and remove.
    public const int BackOffTries = 3;

    /// <summary>The time limit grows for a long way: twice the time at full speed plus 60 s, at least 300 s.</summary>
    public static LegProfile Drilling(double length) => InRock(length, DrillSpeedCap);

    public static LegProfile BackOut(double length) => InRock(length, BackOutSpeedCap);

    private static LegProfile InRock(double length, double speedCap) => new(length, speedCap, DrillAbortSpeed,
        System.Math.Max(DrillTimeLimit, 2 * length / speedCap + 60));
}
