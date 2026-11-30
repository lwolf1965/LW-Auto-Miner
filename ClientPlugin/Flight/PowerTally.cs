using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClientPlugin.Flight;

/// <summary>
/// Power at one moment, in the game's own units. Flows are per second, so a flow times seconds is an amount in the
/// storage units. Consumers: electricity drawn, by group of blocks; charging the miner's batteries is not in it.
/// </summary>
internal sealed record PowerSample(
    IReadOnlyDictionary<string, double> Consumers, double BatteryOut, double BatteryIn, double OtherSources,
    double? GridConsumed, double Charge, double ChargeMax, double Hydrogen, double HydrogenMax, double HydrogenDraw,
    double Speed)
{
    public double Draw => Consumers.Values.Sum();
}

/// <summary>Adds up the power of one stretch of a flight: one state, or all stretches of a trip. Log only.</summary>
internal sealed class PowerTally
{
    private readonly SortedDictionary<string, double> energy = new(StringComparer.Ordinal);
    private PowerSample first, last;

    public double Seconds { get; private set; }
    public double Metres { get; private set; }
    public double Drawn => energy.Values.Sum();
    public double PeakDraw { get; private set; }
    /// <summary>What left the batteries minus what went in, from the flows.</summary>
    public double BatteryFlow { get; private set; }
    public double OtherSources { get; private set; }
    public double GridConsumed { get; private set; }
    public double HydrogenDrawn { get; private set; }
    /// <summary>The same from the stored charge, to check the flows against.</summary>
    public double ChargeUsed { get; private set; }
    public double HydrogenUsed { get; private set; }

    public double Energy(string group) => energy.GetValueOrDefault(group);

    /// <summary><paramref name="before"/> is the sample before this one, also from an earlier stretch.</summary>
    public void Add(PowerSample sample, PowerSample before, double dt)
    {
        first ??= before ?? sample;
        last = sample;
        Seconds += dt;
        Metres += sample.Speed * dt;
        foreach ((string group, double flow) in sample.Consumers)
            energy[group] = energy.GetValueOrDefault(group) + flow * dt;
        PeakDraw = Math.Max(PeakDraw, sample.Draw);
        BatteryFlow += (sample.BatteryOut - sample.BatteryIn) * dt;
        OtherSources += sample.OtherSources * dt;
        GridConsumed += (sample.GridConsumed ?? 0) * dt;
        HydrogenDrawn += sample.HydrogenDraw * dt;
        if (before == null) return;
        ChargeUsed += before.Charge - sample.Charge;
        HydrogenUsed += before.Hydrogen - sample.Hydrogen;
    }

    public string Describe()
    {
        if (last == null) return "no samples";
        string text = FormattableString.Invariant(
            $"time={Seconds:0.0} s moved={Metres:0.0} m charge {first.Charge:0.####}->{last.Charge:0.####} of {last.ChargeMax:0.####} ({Percent(first.Charge, first.ChargeMax)}->{Percent(last.Charge, last.ChargeMax)}) chargeUsed={ChargeUsed:0.#####} batteryFlowSum={BatteryFlow:0.#####} drawnSum={Drawn:0.#####} gridConsumedSum={GridConsumed:0.#####} otherSourcesSum={OtherSources:0.#####} drawAverage={(Seconds > 0 ? Drawn / Seconds : 0):0.#####}/s drawPeak={PeakDraw:0.#####}/s");
        if (first.HydrogenMax > 0 || last.HydrogenMax > 0)
            text += FormattableString.Invariant(
                $" hydrogen {first.Hydrogen:0.##}->{last.Hydrogen:0.##} used={HydrogenUsed:0.###} drawnSum={HydrogenDrawn:0.###}");
        return text + " by group: " + Groups(energy.ToDictionary(p => p.Key, p => p.Value));
    }

    public static string Groups(IReadOnlyDictionary<string, double> values) =>
        values.Count == 0
            ? "none"
            : string.Join("; ", values.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => p.Key + "=" + p.Value.ToString("0.#####", CultureInfo.InvariantCulture)));

    private static string Percent(double now, double max) =>
        max <= 0 ? "-" : (100 * now / max).ToString("0.00", CultureInfo.InvariantCulture) + "%";
}
