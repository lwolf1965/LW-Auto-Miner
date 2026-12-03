using System.Collections.Generic;
using System.Linq;
using ClientPlugin.Probe;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Detectors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Voxels.Components;

namespace ClientPlugin.Flight;

/// <summary>
/// The antennas and ore detectors of a ship, read when asked. A block counts when it works: a switched-off or damaged
/// one is as good as missing (Lone 3 Dec). Read only.
/// </summary>
internal sealed class ShipEquipment
{
    private readonly Ship ship;

    public ShipEquipment(Ship ship) => this.ship = ship;

    public bool HasWorkingAntenna =>
        ship.Info.Blocks.Any(b => b.Block.Working && b.Entity.TryGet<AntennaComponent>() != null);

    /// <summary>The detectors of the ship itself that work; the mother ship's shared ones are not counted.</summary>
    public IEnumerable<OreDetectorComponent> WorkingDetectors() =>
        ship.Info.Blocks.Where(b => b.Block.Working)
            .Select(b => b.Entity.TryGet<OreDetectorBlockServerComponent>()?.Detector).Where(d => d != null);

    public bool HasWorkingDetector => WorkingDetectors().Any();

    /// <summary>The longest range of the working detectors; null without one.</summary>
    public double? DetectorRange => WorkingDetectors().Select(d => (double?)d.Range).Max();
}
