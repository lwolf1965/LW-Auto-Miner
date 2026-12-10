using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ClientPlugin.Localization;

namespace ClientPlugin.Flight;

/// <param name="Label">Empty on a further line of the label above.</param>
internal readonly record struct SheetLine(string Label, string Value, bool Bad = false);

internal sealed record SheetSection(string Title, IReadOnlyList<SheetLine> Lines);

/// <param name="MaxBad">The thrust cannot hold the ship with its cargo.</param>
/// <param name="Allowed">
/// Weak, but a direction the ship may be without (<see cref="MinerFacts.MayMiss"/>): shown in yellow, never as the
/// weakest or in red.
/// </param>
internal readonly record struct ThrustLine(
    string Direction, string Thrust, string Max, bool MaxBad, bool Weakest, bool Allowed = false);

/// <param name="MaxHeading">Which gravity the tonnes are for.</param>
/// <param name="Note">What the tonnes mean.</param>
internal sealed record ThrustSheet(
    string Title, string ThrustHeading, string MaxHeading, string Note, IReadOnlyList<ThrustLine> Lines);

/// <summary>
/// The text of the tooltip on a miner's name, made from <see cref="MinerFacts"/>. Left: mass and thrust. Right: the
/// rest. Immutable and pure.
/// </summary>
internal sealed record MinerSheet(
    string ProblemsTitle, string Problems, SheetSection Mass, ThrustSheet Thrust, IReadOnlyList<SheetSection> Right)
{
    private const double KilogramsPerTonne = 1000;
    private const double NewtonsPerKilonewton = 1000;

    /// <summary>Thrust within this share of the smallest one is marked as the weakest too.</summary>
    private const double SameThrust = 0.001;

    public static MinerSheet Of(MinerFacts facts, UiTexts texts)
    {
        List<string> problems = ProblemsOf(facts, texts);
        return new MinerSheet(texts.InfoProblems,
            problems.Count == 0 ? null : string.Join(" · ", problems),
            MassOf(facts, texts), ThrustOf(facts, texts),
            new[] { EnginesOf(facts, texts), MiningOf(facts, texts), LinkOf(facts, texts) });
    }

    private static List<string> ProblemsOf(MinerFacts facts, UiTexts texts)
    {
        List<string> problems = new();
        if (!facts.HasAntenna) problems.Add(texts.InfoNoAntenna);
        if (!facts.HasOreDetector) problems.Add(texts.InfoNoOreDetector);
        if (!facts.DrillDirectionClear) problems.Add(texts.InfoDrillDirectionUnclear);
        if (facts.MissingThrust.Count > 0)
            problems.Add(texts.InfoNoThrust(string.Join(", ", facts.MissingThrust.Select(texts.Direction))));
        return problems;
    }

    private static SheetSection MassOf(MinerFacts facts, UiTexts texts)
    {
        List<SheetLine> lines = new();
        if (facts.ShipMass is { } mass)
        {
            lines.Add(new SheetLine(texts.InfoShipMass, Tonnes(mass, texts)));
            // The heaviest the ship gets: its own mass and the most cargo the thrust allows (Lone 3 Dec).
            if (facts.CargoLimit is { } most) lines.Add(new SheetLine(texts.InfoFullMass, Tonnes(mass + most, texts)));
        }
        // One decimal like the rows above, so ship + limit adds up to the full mass (Lone 3 Dec).
        if (facts.CargoLimit is { } limit) lines.Add(new SheetLine(texts.InfoCargoLimit, Tonnes(limit, texts)));
        lines.Add(new SheetLine(texts.InfoStorage, Tonnes(facts.Storage, texts)));
        return new SheetSection(texts.InfoMassSection, lines);
    }

    private static ThrustSheet ThrustOf(MinerFacts facts, UiTexts texts)
    {
        if (facts.Thrust is not { } thrust) return null;
        List<ShipDirection> directions = Enum.GetValues<ShipDirection>().ToList();
        // The smallest of the directions the ship needs.
        double smallest = directions.Where(d => d != facts.MayMiss).Min(d => ThrustRules.In(thrust, d));
        bool? space = facts.Gravity is { } g ? ThrustRules.InSpace(g) : null;
        // The tonnes need the ship's weight, and in space the cut-off speed too.
        bool tonnes = facts.ShipMass != null && (space == false || space == true && facts.MinSpeed > 0);
        List<ThrustLine> lines = new();
        foreach (ShipDirection direction in directions)
        {
            double newtons = ThrustRules.In(thrust, direction);
            string max = null;
            bool bad = false;
            if (tonnes && space == true)
                max = texts.TonnesValue(Math.Floor(
                    ThrustRules.MaxCargo(newtons, facts.ShipMass.Value, facts.MinSpeed.Value) / KilogramsPerTonne), 0);
            else if (tonnes)
            {
                double held = ThrustRules.MassHeld(newtons, facts.Gravity.Value);
                max = Tonnes(held, texts);
                bad = held < facts.ShipMass.Value + facts.Cargo;
            }
            bool optional = direction == facts.MayMiss;
            bool small = newtons <= smallest * (1 + SameThrust);
            lines.Add(new ThrustLine(texts.Direction(direction), texts.Number(newtons / NewtonsPerKilonewton, 0), max,
                bad && !optional, small && !optional, optional && (small || bad)));
        }
        string heading = null, note = null;
        if (tonnes)
        {
            string gravity = space == true ? null : texts.GravityValue(facts.Gravity.Value / ThrustRules.StandardGravity);
            heading = gravity ?? texts.InfoSpace;
            note = gravity == null ? texts.InfoSpaceNote : texts.InfoGravityNote(gravity);
        }
        return new ThrustSheet(texts.InfoThrustSection, texts.InfoKilonewtons, heading, note, lines);
    }

    private static SheetSection EnginesOf(MinerFacts facts, UiTexts texts)
    {
        List<SheetLine> lines = facts.Thrusters
            .Select(t => new SheetLine(texts.InfoThrusters(t.Kind), texts.WorkingOf(t.Working, t.Total))).ToList();
        lines.Add(new SheetLine(texts.InfoGyroscopes, texts.WorkingOf(facts.Gyroscopes.Working, facts.Gyroscopes.Total)));
        lines.Add(new SheetLine(texts.InfoBattery, Share(facts.Battery, texts)));
        lines.Add(new SheetLine(texts.InfoHydrogen, Share(facts.Hydrogen, texts)));
        if (facts.OtherPower is { Count: 0 }) lines.Add(new SheetLine(texts.InfoOtherPower, texts.InfoNone));
        else if (facts.OtherPower != null)
            lines.AddRange(facts.OtherPower.Select((p, i) =>
                new SheetLine(i == 0 ? texts.InfoOtherPower : "", texts.CountOf(p.Name, p.Count))));
        if (facts.PowerDraw is { } draw) lines.Add(new SheetLine(texts.InfoPowerDraw, texts.Kilowatts(draw)));
        if (facts.FlightPower is { } power)
            lines.Add(new SheetLine(texts.InfoFlightPower, texts.NeedOfSupply(power.Need, power.Supply), !power.Enough));
        return new SheetSection(texts.InfoEnginesSection, lines);
    }

    private static SheetSection MiningOf(MinerFacts facts, UiTexts texts)
    {
        List<SheetLine> lines = new()
        {
            new SheetLine(texts.InfoDrills, texts.WorkingOf(facts.Drills.Working, facts.Drills.Total))
        };
        if (facts.DrillArea is { } area)
            lines.Add(new SheetLine(texts.InfoDrillArea, texts.AreaValue(area.Width, area.Height)));
        if (facts.DetectorRange is { } range) lines.Add(new SheetLine(texts.InfoOreDetector, texts.Metres(range)));
        return new SheetSection(texts.InfoMiningSection, lines);
    }

    private static SheetSection LinkOf(MinerFacts facts, UiTexts texts)
    {
        SheetLine antenna = new(texts.InfoAntenna, facts.HasAntenna ? texts.InfoPresent : texts.InfoNotFound,
            !facts.HasAntenna);
        SheetLine mother = facts.Mothers.Count == 0
            ? new SheetLine(texts.InfoRegistrationGrid, texts.InfoNotFound, true)
            : new SheetLine(texts.InfoRegistrationGrid, string.Join(", ", facts.Mothers), facts.Mothers.Count > 1);
        return new SheetSection(texts.InfoLinkSection, new[] { antenna, mother });
    }

    private static string Tonnes(double kilograms, UiTexts texts) =>
        texts.TonnesValue(kilograms / KilogramsPerTonne, 1);

    private static string Share(double? share, UiTexts texts) =>
        share is { } value ? texts.Percent(100 * value) : UiTexts.NoValue;

    /// <summary>All texts in reading order. Two sheets with the same text look the same.</summary>
    public string AllText()
    {
        StringBuilder text = new();
        if (Problems != null) text.Append(ProblemsTitle).Append(": ").Append(Problems).Append('\n');
        Write(text, Mass);
        if (Thrust != null)
        {
            text.Append(Thrust.Title).Append(" | ").Append(Thrust.ThrustHeading).Append(" | ")
                .Append(Thrust.MaxHeading).Append(" | ").Append(Thrust.Note).Append('\n');
            foreach (ThrustLine line in Thrust.Lines)
                text.Append(line.Direction).Append(" | ").Append(line.Thrust).Append(" | ").Append(line.Max)
                    .Append(line.MaxBad ? "!" : "").Append(line.Weakest ? " weakest" : "")
                    .Append(line.Allowed ? " allowed" : "").Append('\n');
        }
        foreach (SheetSection section in Right) Write(text, section);
        return text.ToString();
    }

    private static void Write(StringBuilder text, SheetSection section)
    {
        text.Append(section.Title).Append('\n');
        foreach (SheetLine line in section.Lines)
            text.Append(line.Label).Append(" | ").Append(line.Value).Append(line.Bad ? "!" : "").Append('\n');
    }
}
