using System;
using ClientPlugin.Probe;

namespace ClientPlugin.Flight;

internal enum MinerWaitVerdict { Waiting, Gone, GaveUp }

/// <summary>
/// A leg that meets another miner stands and waits until it is gone, then goes on: it does not end the flight (11 Dec:
/// M1 and M5 flew to the same waypoint; two miners come home at the same time). After <see cref="Limit"/> seconds it
/// gives up, as any obstacle. Shared by <see cref="StraightLeg"/> and <see cref="TurningLeg"/>, which keep the ship
/// still and the time off their clock while it waits.
/// </summary>
internal sealed class MinerWait
{
    private const double CheckInterval = 0.5; // how often the wait looks again
    private const double Limit = 180;         // s
    private double waited, age;

    public bool Waiting { get; private set; }

    /// <summary>The name of the miner that is in the way.</summary>
    public string Name { get; private set; }

    /// <summary>True when the obstacle is another miner: the leg waits.</summary>
    public bool TryBegin(string tag, in Obstacle hit)
    {
        if (hit.IsRock || NameTags.FindMiner(new[] { hit.Name }) == null) return false;
        (Waiting, Name, waited, age) = (true, hit.Name, 0, 0);
        FlightLog.Info($"{tag} {hit.Name} is in the way at {hit.Distance:0.0} m: waits until it is gone, then goes on");
        return true;
    }

    /// <param name="look">The rays along the leg, as the leg itself looks.</param>
    public MinerWaitVerdict Tick(string tag, double dt, Func<Sighting> look)
    {
        waited += dt;
        age += dt;
        if (waited > Limit)
        {
            Waiting = false;
            FlightLog.Info($"{tag} {Name} still in the way after {waited:0} s: stopped");
            return MinerWaitVerdict.GaveUp;
        }
        if (age < CheckInterval) return MinerWaitVerdict.Waiting;
        age = 0;
        if (look().InTheWay is { IsRock: false } hit && NameTags.FindMiner(new[] { hit.Name }) != null)
            return MinerWaitVerdict.Waiting;
        Waiting = false;
        FlightLog.Info($"{tag} {Name} is out of the way after {waited:0} s: goes on");
        return MinerWaitVerdict.Gone;
    }
}
