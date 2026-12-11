using System;
using System.Collections.Generic;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>How far a record is from the miner as it is now.</summary>
internal readonly record struct SaveMatch(SavedFlight Flight, double Metres, double Degrees)
{
    public bool Fits => Metres <= ResumeRules.MatchMetres && Degrees <= ResumeRules.MatchDegrees;
}

/// <summary>Which record belongs to a loaded miner, and where its way home starts. Pure.</summary>
internal static class ResumeRules
{
    // The ship may still move while the world is saved (a save takes about 5 s, a drilling miner moves up to 1 m/s). 4 Dec 00:11:
    // M1 was 4.3 m from its record after a load and no record fitted with the old 3 m. First values.
    public const double MatchMetres = 15;
    public const double MatchDegrees = 15;
    /// <summary>This close to the dock line the miner counts as on it.</summary>
    public const double OnDockLine = 1;
    /// <summary>The end of the way out of the dock, with a little extra.</summary>
    public const double NearDock = 23;
    /// <summary>
    /// A drilling miner that a load left in its tunnel goes on drilling when it is this close to the drill line (m) and turned
    /// no more than this from the drill start rotation (degrees; the nose circle turns it 10).
    /// </summary>
    public const double TunnelOffLine = 0.5;
    public const double TunnelTurned = 20;

    /// <summary>The states in which a load does not end the drilling: the miner straightens and drills on.</summary>
    public static bool ContinuesInTunnel(FlightState state) => state is FlightState.DrillRemove or FlightState.DrillCollect;

    /// <summary>
    /// Why a miner in its tunnel cannot drill on (null: it can). <paramref name="depth"/>: along the drill line from where it
    /// began, <paramref name="length"/>: the drilling stretch.
    /// </summary>
    public static string TunnelProblem(double offLine, double turned, double depth, double length, bool cargoFull)
    {
        if (cargoFull) return "the cargo is full";
        if (offLine > TunnelOffLine) return $"{offLine:0.00} m off the drill line (limit {TunnelOffLine:0.0} m)";
        if (turned > TunnelTurned) return $"turned {turned:0.0} deg from the drill rotation (limit {TunnelTurned:0} deg)";
        if (depth < -TunnelOffLine || depth >= length - TunnelOffLine) return $"depth {depth:0.0} m is not inside the stretch of {length:0.0} m";
        return null;
    }

    /// <summary>The drilling stretch is done: a load at its end (11 Dec: M5 at 59.7 of 60.0 m, cargo near empty).</summary>
    public static bool AtLineEnd(double depth, double length) => depth >= length - TunnelOffLine;

    /// <summary>The connector may be this far behind its docked point.</summary>
    private const double BehindDock = 1;

    /// <summary>
    /// The nearest record of this miner and mother ship, a record that fits before any that does not; null when there
    /// is none. Of equally near ones the newest (the last).
    /// </summary>
    public static SaveMatch? Best(IEnumerable<SavedFlight> flights, string minerTag, string minerName, string motherName,
        in Pose now)
    {
        SaveMatch? best = null;
        foreach (SavedFlight flight in flights)
        {
            if (flight.MinerTag != minerTag || flight.MinerName != minerName || flight.MotherName != motherName) continue;
            Pose saved = flight.Ship.ToPose();
            SaveMatch match = new(flight, (saved.Position - now.Position).Length(),
                Degrees(saved.Orientation, now.Orientation));
            if (best is not { } known || match.Fits && !known.Fits || match.Fits == known.Fits && match.Metres <= known.Metres)
                best = match;
        }
        return best;
    }

    private static double Degrees(Quaternion a, Quaternion b)
    {
        double dot = Math.Abs((double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z + (double)a.W * b.W);
        return 2 * Math.Acos(Math.Min(1, dot)) * 180 / Math.PI;
    }

    /// <summary>
    /// The first state of the return, or null with the reason. <paramref name="toDock"/> and <paramref name="across"/>:
    /// the way from the miner's connector to its docked point now, and the part of it across the dock line;
    /// <paramref name="outward"/>: the direction from the dock straight out.
    /// </summary>
    public static FlightState? FirstState(SavedFlight flight, Vector3 toDock, Vector3 across, Vector3 outward,
        out string problem)
    {
        problem = null;
        if (Transitions.IsAtRock(flight.State))
        {
            if (flight.Drill != null) return FlightState.ReturnToStart;
            problem = $"saved in {flight.State} without drill data";
            return null;
        }
        switch (flight.State)
        {
            case FlightState.Turn or FlightState.Approach or FlightState.SavePointAlign or FlightState.FindWayHome or
                FlightState.HomeTurn or FlightState.FlyHome:
                return FlightState.FindWayHome;
            case FlightState.Undock or FlightState.Depart or FlightState.Redock or FlightState.HomeAlign or FlightState.LineUp or FlightState.Dock:
                float outBy = -Vector3.Dot(toDock, outward);
                if (across.Length() <= OnDockLine && outBy >= -BehindDock && outBy <= NearDock) return FlightState.HomeAlign;
                if (toDock.Length() > NearDock) return FlightState.FindWayHome;
                // Near the mother ship and off the dock line (she moved): no turn here.
                problem = $"near the dock but off its line ({across.Length():0.0} m across, {outBy:0.0} m out)";
                return null;
            default:
                problem = $"nothing to return from in {flight.State}";
                return null;
        }
    }
}
