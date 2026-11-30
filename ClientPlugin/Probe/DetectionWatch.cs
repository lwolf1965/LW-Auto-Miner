using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Systems;

namespace ClientPlugin.Probe;

/// <summary>Obstacle probes for every tagged miner on each scan; logs a DETECT block when the result changes.</summary>
internal sealed class DetectionWatch
{
    private sealed class State
    {
        public string Signature;
        public List<string> Lines = new();
    }

    private readonly ConditionalWeakTable<CubeGridComponent, State> states = new();

    public void Update(Session session, ShipScan scan)
    {
        foreach (GridInfo miner in scan.Miners)
        {
            State state = states.GetOrCreateValue(miner.Grid);
            List<string> lines = new();
            ProbeLog.Try("sensor", () => lines.AddRange(ObstacleProbe.Sensors(session, miner)));
            ProbeLog.Try("path query", () => lines.AddRange(ObstacleProbe.Paths(session, miner)));
            state.Lines = lines;

            string signature = string.Join('\n', lines);
            if (signature == state.Signature) continue;
            state.Signature = signature;
            ProbeLog.Info($"DETECT {miner.MinerTag} '{miner.Name}' (changed)");
            foreach (string line in lines) ProbeLog.Info("    " + line);
        }
    }

    public IReadOnlyList<string> Latest(GridInfo miner) =>
        states.TryGetValue(miner.Grid, out State state) ? state.Lines : Array.Empty<string>();
}
