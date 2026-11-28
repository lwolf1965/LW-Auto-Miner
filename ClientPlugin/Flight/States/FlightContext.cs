using ClientPlugin.Probe;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.Core.Game.Data;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Flight;

/// <summary>What the states of one flight share.</summary>
internal sealed class FlightContext
{
    public FlightContext(Session session, FlightPlan plan, OreTarget target)
    {
        Session = session;
        Plan = plan;
        Target = target;
        Input = new ShipInput(plan.Miner.MinerTag, plan.Miner.Grid);
        Miner = plan.Miner;
    }

    public Session Session { get; }
    public FlightPlan Plan { get; private set; }
    public OreTarget Target { get; private set; }
    public ShipInput Input { get; }
    public string Tag => Plan.Miner.MinerTag;
    public CubeGridComponent Grid => Plan.Miner.Grid;

    /// <summary>The miner and the mother ship speed from the newest scan, set before every tick.</summary>
    public GridInfo Miner { get; set; }
    public double MotherSpeed { get; set; }

    /// <summary>
    /// The mother ship as the newest scan has it, for Find way home. <see cref="MotherSpeed"/> reads zero in the states
    /// that allow her to move.
    /// </summary>
    public bool MotherSeen { get; set; }
    public double RealMotherSpeed { get; set; }

    /// <summary>The player pressed Dock.</summary>
    public bool Recalled { get; set; }

    public DoneReason DoneReason { get; set; }

    public bool CargoFull { get; set; }

    /// <summary>Someone undocked the miner while it waited to be unloaded.</summary>
    public bool TakenFromDock { get; set; }

    /// <summary>From 1.</summary>
    public int Trip { get; private set; } = 1;

    /// <summary>Where this trip started. Set by Undock.</summary>
    public DockPose Home { get; set; }

    public ShipScan Scan { get; set; }

    /// <summary>Forgets the last trip. The miner is docked.</summary>
    public void StartTrip(FlightPlan plan, OreTarget target)
    {
        Plan = plan;
        Target = target;
        Trip++;
        (Line, RockAhead, Drill, CargoFull, Home) = (Vector3.Zero, null, null, false, null);
        FlightLog.Info($"{Tag} TRIP {Trip} ore={target.Ore} source='{target.Source}' " +
                       $"marker=({target.Position.X:0.0}, {target.Position.Y:0.0}, {target.Position.Z:0.0}) " +
                       $"distance={Vector3D.Distance(ShipAccess.BoxCentre(Grid), target.Position):0.0} m");
    }

    private DockedPlace dockedAtStart;

    private Pose MotherPose => PoseOf(Plan.Mother.Grid);

    public static Pose PoseOf(CubeGridComponent grid)
    {
        var transform = ShipAccess.Transform(grid);
        return new Pose(transform.Position, transform.Orientation);
    }

    public void RememberHome()
    {
        var data = Grid.Entity.Data;
        var centre = data.Has<BoundingBoxData>() ? data.Get<BoundingBoxData>().BoundingBox.Center : Vector3.Zero;
        Home = DockPose.Capture(MotherPose, PoseOf(Grid), PivotNow(), Plan.Axis, centre);
        dockedAtStart = Home.Place(MotherPose);
    }

    /// <summary>For the log: how far the dock has moved and turned with the mother ship since the trip started.</summary>
    public string DescribeHomeMove()
    {
        var place = HomePlace();
        return $"dock moved {(place.Pivot - dockedAtStart.Pivot).Length():0.00} m and turned " +
               $"{ShipAccess.AngleDegrees(place.Orientation, dockedAtStart.Orientation):0.00} deg since the start";
    }

    public DockedPlace HomePlace() => Home.Place(MotherPose);

    /// <summary>The end of the way out of the dock, for the middle of the ship box.</summary>
    public Vector3D HomePoint() => Home.BoxCentreOut(MotherPose, MiningScenario.Departure.Length);

    public Vector3D PivotNow() => Plan.Connector.WorldSpacePivotTransform.Position;

    public bool DockedOnMother =>
        Plan.Connector.IsConnected &&
        Plan.Connector.GetConnectedRoot()?.TryGet<CubeGridComponent>() == Plan.Mother.Grid;

    /// <summary>On the way into the dock the mother ship is not an obstacle.</summary>
    public ObstacleCheck DockCheck() => new(Session, Grid, new[] { Grid, Plan.Mother.Grid });

    public string DescribeDocking()
    {
        var place = HomePlace();
        var pivot = PivotNow();
        return $"connector {(pivot - place.Pivot).Length():0.000} m from its docked point " +
               $"({DockPose.Across(pivot, place).Length():0.000} m across), turned " +
               $"{ShipAccess.AngleDegrees(ShipAccess.Transform(Grid).Orientation, place.Orientation):0.00} deg from the docked rotation, " +
               $"speed={ShipAccess.Velocity(Grid).Length():0.000}, parkingBrake={Grid.HasActiveParkingBrake}{DescribeMagnet()}";
    }

    private MechanicalBlockCounterpartAlignmentComponent Alignment =>
        Plan.ConnectorBlock.TryGet<MechanicalBlockCounterpartAlignmentComponent>();

    private string DescribeMagnet() =>
        Alignment is { } alignment ? $", connector pull status={alignment.CurrentStatus}" : "";

    /// <summary>False if the connector has no pull.</summary>
    public bool Magnet(bool on)
    {
        if (Alignment is not { } alignment) return false;
        if (on) alignment.RequestStartAligning();
        else alignment.RequestStopAligning();
        return true;
    }
    /// <summary>World direction of the approach; drilling and going back follow it. Set by Approach.</summary>
    public Vector3 Line { get; set; }

    /// <summary>How far the nearest rock seen was beyond the approach's end, or null. Set by Approach.</summary>
    public double? RockAhead { get; set; }

    /// <summary>The drilling of this flight, from the first time Drill is entered.</summary>
    public DrillRun Drill { get; set; }

    public ObstacleCheck DrillPathCheck() => new(Session, Grid, new[] { Grid });

    public RockInPath RockInDrillPath() => new(Grid, Drill.Bodies.Found, DrillPathCheck());

    /// <summary>
    /// A stretch in rock: rock does not count. Without a <paramref name="heading"/> the drill start rotation is held.
    /// </summary>
    public StraightLeg InRockLeg(Vector3 axis, Vector3 direction, LegProfile profile, bool contactEndsLeg = false,
        Quaternion? heading = null) =>
        new(Tag, Input, new ObstacleCheck(Session, Grid, new[] { Grid }), axis, direction, profile,
            rockStandOff: null, inRock: true, heading: heading ?? Drill.Start.Orientation) { ContactEndsLeg = contactEndsLeg };
}
