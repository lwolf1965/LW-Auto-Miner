namespace ClientPlugin.Flight;

/// <summary>Open space ahead on the drill line, seen on several looks in a row.</summary>
internal sealed class GapWatch
{
    private readonly FlightContext context;
    private double age;
    private int openLooks;

    public GapWatch(FlightContext context) => this.context = context;

    public bool Open(double dt)
    {
        age += dt;
        if (age < MiningScenario.GapCheckInterval) return false;
        age = 0;

        RockInPath.Result seen = context.RockInDrillPath().Look(context.Plan.Nose, context.Line, context.Drill.Start.Orientation,
            MiningScenario.GapLookAhead);
        openLooks = seen.Open ? openLooks + 1 : 0;
        if (openLooks < MiningScenario.GapLooks) return false;
        FlightLog.Info($"{context.Tag} GAP open space at depth={context.Drill.Depth:0.000}: no rock within " +
                       $"{MiningScenario.GapLookAhead:0} m ahead of the ship ({seen.Describe()}), " +
                       $"asteroid bodies known: {context.Drill.Bodies.Found.Count}");
        return true;
    }
}
