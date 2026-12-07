using System;
using System.Collections.Generic;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class StateTests
{
    private const string Home = "FindWayHome FlyHome HomeAlign LineUp Dock WaitUnload Done";

    /// <summary>A state that does what the script says: first on entering, then once per tick.</summary>
    private sealed class Scripted : IFlightState
    {
        private readonly Queue<StateOutcome> outcomes;
        public Scripted(FlightState state, params StateOutcome[] script)
        {
            Status = state.ToString();
            outcomes = new Queue<StateOutcome>(script);
        }
        public string Status { get; }
        public StatusLight Light => null;
        public StateOutcome Enter() => outcomes.Dequeue();
        public StateOutcome Tick(double dt) => outcomes.Dequeue();
    }

    private static string Run(Dictionary<FlightState, Queue<StateOutcome[]>> scripts, out StateOutcome last)
    {
        List<string> path = new();
        FlightMachine machine = new(state => new Scripted(state, scripts[state].Dequeue()),
            (from, signal, to) => path.Add(to.ToString()));
        last = machine.Start(FlightState.Undock);
        for (int i = 0; i < 100 && last.Failure == StopReason.None && machine.State != FlightState.Done; i++)
            last = machine.Tick(0.1);
        return string.Join(" ", path);
    }

    private static Queue<StateOutcome[]> Times(params StateOutcome[][] visits) => new(visits);

    private static Queue<StateOutcome[]> Once() => Times(new[] { StateOutcome.Running, StateOutcome.Completed });

    private static Dictionary<FlightState, Queue<StateOutcome[]>> Straight()
    {
        Dictionary<FlightState, Queue<StateOutcome[]>> all = new();
        foreach (FlightState state in Enum.GetValues(typeof(FlightState))) all[state] = Once();
        return all;
    }

    public static void AWholeRunWithoutTrouble()
    {
        Assert.Equal("Depart Turn Approach DrillRemove ReturnToStart Align " + Home, Run(Straight(), out StateOutcome last));
        Assert.Equal(FlightSignal.Completed, last.Signal ?? FlightSignal.GiveUp);
    }

    private static StateOutcome[] Later(FlightSignal signal) => new[] { StateOutcome.Running, StateOutcome.Raise(signal) };

    private static StateOutcome[] AtOnce(FlightSignal signal) => new[] { StateOutcome.Raise(signal) };

    public static void BothEscapesThenOnToTheEnd()
    {
        Dictionary<FlightState, Queue<StateOutcome[]>> scripts = Straight();
        scripts[FlightState.DrillRemove] = Times(Later(FlightSignal.OreAhead), AtOnce(FlightSignal.OreAhead),
            Later(FlightSignal.Blocked), Once().Dequeue());
        scripts[FlightState.DrillCollect] = Times(Later(FlightSignal.Blocked), Later(FlightSignal.NoOreAhead));
        scripts[FlightState.Stuck] = Times(AtOnce(FlightSignal.Escape), AtOnce(FlightSignal.Escape));
        scripts[FlightState.BackOff] = Times(Later(FlightSignal.Circle), Later(FlightSignal.Resume));
        scripts[FlightState.NoseCircle] = Times(Later(FlightSignal.Resume));
        Assert.Equal("Depart Turn Approach DrillRemove DrillCollect Stuck BackOff NoseCircle DrillRemove DrillCollect " +
                     "DrillRemove Stuck BackOff DrillRemove ReturnToStart Align " + Home, Run(scripts, out _));
    }

    public static void GivingUpAndTheEndOfDrillingGoBack()
    {
        Assert.Equal(FlightState.ReturnToStart, Transitions.Next(FlightState.Stuck, FlightSignal.GiveUp));
        foreach (FlightState drilling in new[] { FlightState.DrillRemove, FlightState.DrillCollect })
        {
            Assert.Equal(FlightState.ReturnToStart, Transitions.Next(drilling, FlightSignal.Completed));
            Assert.Equal(FlightState.Stuck, Transitions.Next(drilling, FlightSignal.Blocked));
            Assert.True(Transitions.IsAtRock(drilling));
        }
        Assert.True(Transitions.IsAtRock(FlightState.BackOff));
        Assert.True(Transitions.IsAtRock(FlightState.NoseCircle));
    }

    public static void AGapIsCrossedAndTheEndOfRockGoesBack()
    {
        Dictionary<FlightState, Queue<StateOutcome[]>> scripts = Straight();
        scripts[FlightState.DrillRemove] = Times(Later(FlightSignal.GapAhead), Later(FlightSignal.OreAhead));
        scripts[FlightState.DrillCollect] = Times(Later(FlightSignal.GapAhead));
        scripts[FlightState.GapTravel] = Times(Later(FlightSignal.Completed), AtOnce(FlightSignal.NoRock));
        Assert.Equal("Depart Turn Approach DrillRemove GapTravel DrillRemove DrillCollect GapTravel ReturnToStart Align " + Home,
            Run(scripts, out _));
        Assert.True(Transitions.IsAtRock(FlightState.GapTravel));
        Assert.Equal(FlightState.Stuck, Transitions.Next(FlightState.GapTravel, FlightSignal.Blocked));
    }

    public static void NoRockEndsTheRun()
    {
        Dictionary<FlightState, Queue<StateOutcome[]>> scripts = Straight();
        scripts[FlightState.Approach] = Times(new[] { StateOutcome.Raise(FlightSignal.NoRock) });
        Assert.Equal("Depart Turn Approach " + Home, Run(scripts, out _));
    }

    public static void AnUnloadedMinerGoesAgain()
    {
        Dictionary<FlightState, Queue<StateOutcome[]>> scripts = Straight();
        foreach (FlightState state in new List<FlightState>(scripts.Keys)) scripts[state] = Times(Once().Dequeue(), Once().Dequeue());
        scripts[FlightState.WaitUnload] = Times(Later(FlightSignal.NextTrip), Later(FlightSignal.Completed));
        const string trip = "Depart Turn Approach DrillRemove ReturnToStart Align FindWayHome FlyHome HomeAlign LineUp Dock WaitUnload";
        Assert.Equal(trip + " Undock " + trip + " Done", Run(scripts, out _));
    }

    public static void DockSendsTheMinerHome()
    {
        foreach (FlightState early in new[] { FlightState.Turn, FlightState.Approach })
            Assert.Equal(FlightState.FindWayHome, Transitions.Next(early, FlightSignal.Recall));
        Assert.Equal(FlightState.HomeAlign, Transitions.Next(FlightState.Depart, FlightSignal.Recall));
        Assert.Equal(FlightState.Done, Transitions.Next(FlightState.Undock, FlightSignal.Recall), "still waiting in the dock");
        Assert.Equal(FlightState.Done, Transitions.Next(FlightState.WaitUnload, FlightSignal.Completed));
        foreach (FlightState home in new[] { FlightState.FlyHome, FlightState.Dock, FlightState.WaitUnload })
            Assert.False(Transitions.IsAtRock(home), home + " is away from the rock");
    }

    public static void AMinerThatDoesNotMoveAfterUndockingDocksAgain()
    {
        Assert.Equal(FlightState.Redock, Transitions.Next(FlightState.Depart, FlightSignal.NotMoving));
        Assert.Equal(FlightState.Redock, Transitions.Next(FlightState.Undock, FlightSignal.Drifting));
        Assert.Equal(FlightState.Redock, Transitions.Next(FlightState.Undock, FlightSignal.NoHomeLink));
        Assert.False(Transitions.IsAtRock(FlightState.Redock));
    }

    public static void AMovingMotherShipOnTheWayHomeStartsTheWayHomeAgain()
    {
        FlightState[] wayHome = new[] { FlightState.FlyHome,
            FlightState.HomeAlign, FlightState.LineUp, FlightState.Dock };
        foreach (FlightState state in wayHome)
        {
            Assert.Equal(FlightState.FindWayHome, Transitions.Next(state, FlightSignal.MotherMoved), state.ToString());

            List<FlightState> abandoned = new();
            FlightMachine machine = new(s => new Left(s, abandoned));
            machine.Start(state);
            StateOutcome outcome = machine.Interrupt(FlightSignal.MotherMoved);
            Assert.Equal(FlightState.FindWayHome, machine.State, state.ToString());
            Assert.Equal(StopReason.None, outcome.Failure);
            Assert.Equal(state.ToString(), string.Join(" ", abandoned), "only the state that was left");
        }
    }

    public static void AMinerDockedByHandOnTheWayHomeIsDocked()
    {
        // 4 Dec: M1 waited in Find way home, a pilot flew it into the dock, and the flight stayed until Stop.
        foreach (FlightState state in new[] { FlightState.FindWayHome, FlightState.FlyHome, FlightState.HomeAlign, FlightState.LineUp })
        {
            Assert.True(Transitions.IsWayHome(state), state.ToString());
            Assert.Equal(FlightState.Dock, Transitions.Next(state, FlightSignal.DockedByHand), state.ToString());
        }
        Assert.False(Transitions.IsWayHome(FlightState.Dock));
        Assert.False(Transitions.IsWayHome(FlightState.DrillRemove));
    }

    public static void AFlightThatEndsUndoesOnlyTheCurrentState()
    {
        List<FlightState> abandoned = new();
        FlightMachine machine = new(s => new Left(s, abandoned));
        machine.Start(FlightState.Dock);
        machine.Abandon();
        Assert.Equal("Dock", string.Join(" ", abandoned));

        abandoned.Clear();
        FlightMachine done = new(s => new Left(s, abandoned));
        done.Start(FlightState.Done);
        done.Abandon();
        Assert.Equal(0, abandoned.Count, "nothing is left on after Done");
    }

    /// <summary>A state that stays, and notes that it was left before it was over.</summary>
    private sealed class Left : IFlightState
    {
        private readonly FlightState state;
        private readonly List<FlightState> abandoned;
        public Left(FlightState state, List<FlightState> abandoned) => (this.state, this.abandoned) = (state, abandoned);
        public string Status => state.ToString();
        public StatusLight Light => null;
        public StateOutcome Enter() => StateOutcome.Running;
        public StateOutcome Tick(double dt) => StateOutcome.Running;
        public void Abandon() => abandoned.Add(state);
    }

    public static void AFailureStopsInAnyState()
    {
        Dictionary<FlightState, Queue<StateOutcome[]>> scripts = Straight();
        scripts[FlightState.ReturnToStart] = Times(new[] { StateOutcome.Running, StateOutcome.Fail(StopReason.BackOutBlocked) });
        Assert.Equal("Depart Turn Approach DrillRemove ReturnToStart", Run(scripts, out StateOutcome last));
        Assert.Equal(StopReason.BackOutBlocked, last.Failure);
    }

    public static void AWrongSignalIsAnError()
    {
        bool thrown = false;
        try { Transitions.Next(FlightState.Turn, FlightSignal.Blocked); }
        catch (InvalidOperationException) { thrown = true; }
        Assert.True(thrown);
        Assert.False(Transitions.IsAtRock(FlightState.Approach));
        Assert.True(Transitions.IsAtRock(FlightState.Stuck));
    }

    public static void ThreeTriesAtOneSpotThenBack()
    {
        EscapePolicy policy = new(1, 3);
        Assert.Equal(0, policy.Next(39.6));
        Assert.Equal(0, policy.Next(39.9));
        Assert.Equal(0, policy.Next(39.2), "short of the first stall is the same spot");
        Assert.Equal(EscapePolicy.GoBack, policy.Next(40.5), "less than 1 m new progress");
        Assert.Equal(4, policy.StallsHere);
    }

    public static void NewProgressStartsTheCountAgain()
    {
        EscapePolicy policy = new(1, 3);
        for (int i = 0; i < 20; i++) Assert.Equal(0, policy.Next(10 + i * 1.2), "stall " + i);
        policy = new EscapePolicy(1, 3);
        policy.Next(10);
        policy.Next(10.4);
        policy.Next(10.8);
        Assert.Equal(0, policy.Next(11.2), "1 m beyond the first stall of the spot");
        Assert.Equal(1, policy.StallsHere);
    }

    public static void MoreMethodsAreTriedInOrder()
    {
        EscapePolicy policy = new(1, 2, 1);
        Assert.Equal(0, policy.Next(5));
        Assert.Equal(0, policy.Next(5));
        Assert.Equal(1, policy.Next(5));
        Assert.Equal(EscapePolicy.GoBack, policy.Next(5));
    }

    public static void OreNamesFromTheGame()
    {
        foreach (string ore in new[] { "CobaltOre", "CopperOre", "GoldOre", "IceOre", "IronOre", "LeadOre", "NickelOre", "Silicon" })
            Assert.True(OreNames.IsOre(ore), ore);
        foreach (string rock in new[] { "AsteroidRocks01", "AsteroidRocks02", "AsteroidRocks03", "unknown", null })
            Assert.False(OreNames.IsOre(rock), rock ?? "null");
    }

    public static void SweepCoversTheCutNowAndAhead()
    {
        Vector3D from = new(0, 0, 0);
        Vector3D to = new(0, 0, 2);
        Assert.True(OreSweep.Contains(new Vector3D(0, 0, 4.4), from, to, 2.5), "2 m beyond the cut front");
        Assert.False(OreSweep.Contains(new Vector3D(0, 0, 4.6), from, to, 2.5), "further");
        Assert.True(OreSweep.Contains(new Vector3D(2.4, 0, 1), from, to, 2.5), "side");
        Assert.False(OreSweep.Contains(new Vector3D(2.6, 0, 1), from, to, 2.5));
        Assert.True(OreSweep.Contains(new Vector3D(0, 0, -2.4), from, to, 2.5), "the back of the cut as it is now");
        Assert.True(OreSweep.Contains(new Vector3D(1, 1, 0), from, from, 2.5), "no movement is a ball");
    }

    public static void TheWayBackTakesTheFirstFreeCorner()
    {
        int[] back = { 5, 4, 3, 2, 1 };
        Assert.Equal(2, WayBack.FirstClear(back, c => c <= 3), "newest corners are blocked");
        Assert.Equal(0, WayBack.FirstClear(back, _ => true), "the newest is free");
        Assert.Equal(-1, WayBack.FirstClear(back, _ => false), "none is free");
        int[] route = WayBack.Route(back, 2);
        Assert.Equal(3, route.Length);
        Assert.Equal(3, route[0], "first corner of the route");
        Assert.Equal(1, route[2], "the corner nearest the dock is last");
    }

    public static void AStraightWayKeepsNoCornerButADetourDoes()
    {
        Vector3 start = new(0, 0, 0);
        List<Vector3> straight = new() { new(0.5f, 0, 10), new(-0.8f, 0, 20), new(0.3f, 0, 30) };
        Assert.Equal(-1, WayTrack.Bend(start, straight, new Vector3(0, 0, 40), 2), "drift under 2 m is no bend");
        List<Vector3> detour = new() { new(0, 0, 10), new(6, 0, 20), new(1, 0, 30) };
        Assert.Equal(1, WayTrack.Bend(start, detour, new Vector3(0, 0, 40), 2), "the far side of the rock is the corner");
    }

    public static void TooManyCornersLoseTheMostStraightOnesAndKeepBothEnds()
    {
        List<Vector3> way = new() { new(0, 0, 0), new(0, 0, 10), new(0, 0, 20), new(20, 0, 20), new(20, 0, 40) };
        WayTrack.Thin(way, 4);
        Assert.Equal(4, way.Count);
        Assert.True(way[0] == new Vector3(0, 0, 0), "the first stays");
        Assert.True(way[^1] == new Vector3(20, 0, 40), "the newest stays");
        Assert.True(way.Contains(new Vector3(0, 0, 20)) && way.Contains(new Vector3(20, 0, 20)), "the two real corners stay");
    }
}
