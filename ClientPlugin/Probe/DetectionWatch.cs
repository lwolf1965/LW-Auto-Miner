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
        foreach (var miner in scan.Miners)
        {
            var state = states.GetOrCreateValue(miner.Grid);
            var lines = new List<string>();
            ProbeLog.Try("sensor", () => lines.AddRange(ObstacleProbe.Sensors(session, miner)));
            ProbeLog.Try("path query", () => lines.AddRange(ObstacleProbe.Paths(session, miner)));
            state.Lines = lines;

            var signature = string.Join('\n', lines);
            if (signature == state.Signature) continue;
            state.Signature = signature;
            ProbeLog.Info($"DETECT {miner.MinerTag} '{miner.Name}' (changed)");
            foreach (var line in lines) ProbeLog.Info("    " + line);
        }
    }

    public IReadOnlyList<string> Latest(GridInfo miner) =>
        states.TryGetValue(miner.Grid, out var state) ? state.Lines : Array.Empty<string>();
}
