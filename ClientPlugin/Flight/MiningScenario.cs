using System;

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

    /// <summary>Room kept to rock ahead of the dock, besides half the ship box diagonal, when the departure is shorter than 20 m.</summary>
    public const double DepartRockGap = 2;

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

    /// <summary>The mother ship counts as moving after this long above the speed limit without a break.</summary>
    public const double MotherMovingSeconds = 0.5;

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

    // A miner with its drills down, in gravity: up, level to above the goal, then down. First values.
    /// <summary>The cruise height over the higher of dock and ore point. Lone, 1 Dec: 100 m for the first test.</summary>
    public const double LevelHeight = 100;
    /// <summary>A climb or a level flight shorter than this is left out.</summary>
    public const double LevelShortest = 1;
    /// <summary>Nearer than this to the home point, level, the way home is the straight one of other miners.</summary>
    public const double LevelSkipDistance = 30;

    public static LegProfile LineUp(double length) => new(length, DockSpeedCap, DockAbortSpeed);

    public static LegProfile Docking(double length) => new(length, DockSpeedCap, DockAbortSpeed,
        Math.Max(120, 2 * length / DockSpeedCap + 60));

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
    /// <summary>How often the rest of the line is checked for ore the collect cuts can reach, and how many empty
    /// checks in a row end the line.</summary>
    public const double LineOreInterval = 1;
    public const int LineOreLooks = 2;

    // New lines from the save point, when a line has no more ore in reach. First values.
    /// <summary>False: one line only, as before.</summary>
    public static readonly bool NewLines = true;
    // The places for them are a grid around the first line, as far as lines cross the ore box. The one with the most
    // ore in reach is drilled next, counted anew before each line, until the cargo is full or none has enough. The
    // grid step and "enough" are plugin settings (LineSettings).
    /// <summary>
    /// Nearer than this to the drill start along the line, and farther than <see cref="SidewaysFrom"/> off it, the ship
    /// is in a sideways move to or from a new line.
    /// </summary>
    public const double SidewaysDepth = 4;            // m
    public const double SidewaysFrom = 1.5;           // m
    /// <summary>The grid reaches at most this many steps from the first line to each side.</summary>
    public const int MaxGridSteps = 12;
    /// <summary>The count of all places goes on in the next update after this long in one.</summary>
    public const double SearchSliceMilliseconds = 3;
    /// <summary>The log-only count at the first drill start stands still at most this long.</summary>
    public const double FirstCountMilliseconds = 500;

    /// <summary>A new flight starts on another line when that holds this many times the ore cells of the first one.</summary>
    public const double BetterLineFactor = 2;
    /// <summary>The check of a sideways move takes the ship box this much bigger on every side.</summary>
    public const double PathMargin = 0.3;             // m
    /// <summary>
    /// How far back out of the rock, along the line, a move to another line may go to find room to move sideways,
    /// shortest first, in m. Not tuned.
    /// </summary>
    public static readonly double[] ViaBacks = { 4, 8, 12, 16, 24, 32, 40 };
    /// <summary>
    /// How far a miner whose straight way home is blocked may back off, in free space, to find a way round, shortest
    /// first, in m. Not tuned.
    /// </summary>
    public static readonly double[] FreeWayDistances = { 25, 50, 100, 200, 300 };
    /// <summary>The rays for the asteroid bodies along a drill line run this far past the end of the plan, in m.</summary>
    public const double BodyRayExtra = 20;
    /// <summary>The four side rays along a drill line run this far from the line, in m. Not tuned.</summary>
    public const double BodyRaySpread = 8;
    /// <summary>The most checks (one straight move each) the search for a way through free space may make.</summary>
    public const int FreeWayChecks = 600;
    /// <summary>The search for a way through free space may take this long in one tick, in ms.</summary>
    public const double FreeWayTickMilliseconds = 4;
    /// <summary>The moves to a new line, sideways and forward, may end this far short.</summary>
    public const double NewLineShort = 0.5;           // m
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
        Math.Max(DrillTimeLimit, 2 * length / DrillSpeedCap + 60));

    // Loose items: slow down to this and pass; a slow ship pushes them away.
    public const double LoosePassSpeed = 5;
    /// <summary>The limit holds until the ship is this far beyond where the item was seen.</summary>
    public const double LoosePassMargin = 8;

    // The escapes. Both start by backing off.
    public const double BackOffDistance = 2;

    /// <summary>
    /// Each further stall at the same spot backs off this much more, so the drills (5 m ahead of the hull middle) come
    /// back over the narrow place where the hull middle sits against rock, and the circle or remove widens it.
    /// </summary>
    public const double BackOffGrow = 4;

    public const double BackOffMax = 14;

    public static double BackOff(int stallsHere) =>
        Math.Min(BackOffMax, BackOffDistance + BackOffGrow * Math.Max(0, stallsHere - 1));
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
    public const double ReturnCollectedSpeedCap = 1; // m/s, the collected part on the way back
    public const double FastBackSpeedCap = 10;       // m/s
    public const double FastBackAbortSpeed = 11.5;   // faster than this stops the flight
    public const double FastBackAcceleration = 0.5;  // m/s2, at most; a heavy ship plans with less
    public const double AlignedOffLine = 0.2;        // m, at most
    public const double AlignedTurned = 0.5;         // degrees from the drill start rotation, at most
    /// <summary>The turn straight may take this long; then the miner goes on slowly.</summary>
    public const double LineUpSeconds = 10;
    /// <summary>Still off the line after turning: backing this much further, slowly, brings the ship onto it.</summary>
    public const double LineUpBack = 4;              // m
    /// <summary>A way shorter than this is not worth lining up for.</summary>
    public const double FastBackShortest = 10;       // m

    // Forward through the old tunnel to its end.
    public const double TunnelEntrySpeedCap = 5;     // m/s
    public const double TunnelEntryAbortSpeed = 6.5;

    public static LegProfile TunnelEntry(double length) => new(length, TunnelEntrySpeedCap, TunnelEntryAbortSpeed,
        FastLimitSeconds(length));

    /// <summary>
    /// The narrower part of the tunnel, that collecting left, rock ignored: planned braking sets the speed on a short
    /// way. A touch ends the leg, and collecting starts there.
    /// </summary>
    public static LegProfile TunnelCollected(double length) => TunnelEntry(length);

    /// <summary>
    /// This many metres before the point where a line stopped, the drills start again. The flight with the rays ends
    /// at least this far before the collected part.
    /// </summary>
    public const double ResumeShort = 2;

    public static LegProfile FastBack(double length) => new(length, FastBackSpeedCap, FastBackAbortSpeed,
        FastLimitSeconds(length), FastBackAcceleration);

    private static double FastLimitSeconds(double length) =>
        Math.Max(DrillTimeLimit, 2 * length / BackOutSpeedCap + 60);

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
    /// <summary>A little push forward after every quarter turn: this times the speed, for this many seconds. First values.</summary>
    public const double CirclePushFactor = 2;
    public const double CirclePushSeconds = 1;
    /// <summary>Collect goes back to remove after one full turn without ore ahead.</summary>
    public const double CircleClearSeconds = CircleTurnSeconds;
    public const double CircleBackSpeed = 0.2;       // m/s, at most, back to the line
    public const double CircleAcceleration = 0.5;    // m/s2, at most
    public const double CircleGain = 2;              // 1/s: gyroscope turn rate per radian of error
    /// <summary>The circle gives up when it gains less than 0.1 m in one time round.</summary>
    public const double CircleNoProgressSeconds = CircleTurnSeconds;
    public const double CircleTimeLimit = 120;

    // Collect starts straight while the collect cuts and the ship have only empty space ahead. First values.
    /// <summary>How far ahead the asteroid data is read for this.</summary>
    public const double ReachLookAhead = 12;
    /// <summary>The circle starts this far before the first material.</summary>
    public const double ReachStopShort = 1;
    public const double ReachSpeed = DrillSpeedCap;
    public const double ReachBraking = 0.25;         // m/s2
    /// <summary>Reaching these during the circle is stuck (a straight stretch allows 0.3 m and 3 degrees).</summary>
    public const double CircleMaxOffLine = 1;
    public const double CircleMaxTurned = 25;        // degrees from the drill start rotation
    public const double StraightenDegrees = 1.5;     // straight enough to drill on
    public const double StraightenSeconds = 6;       // then drill on anyway
    /// <summary>
    /// Escapes at one spot, in order, each once: circle, back off and remove, circle, back off and remove, circle, back off
    /// and remove (EscapeMethod by position, even places the circle). A rock stall that is only the hull against rock
    /// needs the circle to widen the tunnel again (4 Dec: M5 stalled 4 times at one spot with remove alone).
    /// </summary>
    public static readonly int[] EscapeOrder = { 1, 1, 1, 1, 1, 1 };

    /// <summary>The time limit grows for a long way: twice the time at full speed plus 60 s, at least 300 s.</summary>
    public static LegProfile Drilling(double length) => InRock(length, DrillSpeedCap);

    public static LegProfile BackOut(double length) => InRock(length, BackOutSpeedCap);

    public static LegProfile ReturnCollected(double length) => InRock(length, ReturnCollectedSpeedCap);

    private static LegProfile InRock(double length, double speedCap) => new(length, speedCap, DrillAbortSpeed,
        Math.Max(DrillTimeLimit, 2 * length / speedCap + 60));
}
