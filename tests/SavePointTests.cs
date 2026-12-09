using System.Collections.Generic;
using ClientPlugin.Flight;
using Keen.VRage.Library.Mathematics;

namespace LwAutoMiner.Tests;

public static class SavePointTests
{
    private static SavePoint At(Vector3 line) => new(new DrillPlan(-17, 52, 5.87, 46.3),
        new Pose(new Vector3D(54147.899, -11101.495, -362008.208), new Quaternion(0, 0, 0, 1)), line,
        new Vector3D(54159.6, -11098.3, -361996.9));

    public static void TheSameMarkerKeepsTheSavePointAndAnotherDepositDoesNot()
    {
        SavePoint point = At(new Vector3(0, 0, 1));
        Assert.True(point.Serves(point.Marker), "same marker");
        Assert.True(point.Serves(point.Marker + new Vector3D(3, 0, 0)), "the marker crept a little");
        Assert.False(point.Serves(point.Marker + new Vector3D(0, 90, 0)), "another deposit");
    }

    public static void TheWayToTheLineGoesAcrossItOnly()
    {
        SavePoint point = At(new Vector3(0, 0, 1));
        Vector3 across = point.Across(point.Start.Position + new Vector3D(0.4, -0.3, 7));
        Assert.Near(-0.4, across.X, "x");
        Assert.Near(0.3, across.Y, "y");
        Assert.Near(0, across.Z, "nothing along the line");
        Assert.Near(0, point.Across(point.Start.Position + new Vector3D(0, 0, -12)).Length(), "on the line");
    }

    public static void ALaterTripLinesUpAtTheSavePointAndGoesThroughTheTunnel()
    {
        List<FlightState> path = new();
        FlightState state = FlightState.Approach;
        foreach (FlightSignal signal in new[] { FlightSignal.AtSavePoint, FlightSignal.Completed, FlightSignal.Completed })
            path.Add(state = Transitions.Next(state, signal));
        Assert.Equal("SavePointAlign TunnelFlight DrillRemove", string.Join(" ", path));
    }

    public static void TheTunnelEndsInDrillingStuckOrTheWayBack()
    {
        Assert.Equal(FlightState.ReturnToStart, Transitions.Next(FlightState.TunnelFlight, FlightSignal.NoRock));
        Assert.Equal(FlightState.Stuck, Transitions.Next(FlightState.TunnelFlight, FlightSignal.Blocked));
        Assert.True(Transitions.IsAtRock(FlightState.TunnelFlight), "in the tunnel");
        Assert.False(Transitions.IsAtRock(FlightState.SavePointAlign), "the save point is open space");
    }

    public static void DockAtTheSavePointGoesHome()
    {
        Assert.Equal(FlightState.FindWayHome, Transitions.Next(FlightState.SavePointAlign, FlightSignal.Recall));
        Assert.Equal(FlightState.FindWayHome, Transitions.Next(FlightState.TunnelFlight, FlightSignal.Recall));
    }
}
