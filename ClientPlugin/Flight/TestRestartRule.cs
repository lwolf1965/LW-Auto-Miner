using System;

namespace ClientPlugin.Flight;

/// <summary>
/// TEST RULE to shorten tests, to be removed with <see cref="MiningScenario.TestRestart"/>. After any normal trip the
/// next one starts when there is enough free room and the cargo stopped changing, also with ore on board.
/// </summary>
internal sealed class TestRestartRule
{
    private const double SameCargoKg = 1;

    private double? stillMass;
    private double still;

    /// <summary>Normal: it drilled, was not called home by the player and was not stuck.</summary>
    public static bool Repeats(bool drilled, bool dockPressed, bool stuck) => drilled && !dockPressed && !stuck;

    /// <summary>Whole tonnes, as the dialog shows them; null without a maximum.</summary>
    public static double? FreeTonnes(CargoLoad load) => load.MaxTonnes - load.Tonnes;

    public bool Ready(CargoLoad load, bool connected, double dt)
    {
        if (!connected)
        {
            stillMass = null;
            still = 0;
            return false;
        }
        if (stillMass is { } mass && Math.Abs(load.CargoMass - mass) <= SameCargoKg) still += dt;
        else (stillMass, still) = (load.CargoMass, 0);
        return still >= MiningScenario.TestRestartStillSeconds && FreeTonnes(load) >= MiningScenario.TestRestartFreeTonnes;
    }
}
