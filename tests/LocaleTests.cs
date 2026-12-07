using System;
using System.Linq;
using System.Reflection;
using ClientPlugin.Flight;
using ClientPlugin.Localization;

namespace LwAutoMiner.Tests;

/// <summary>Every language is complete, keeps the values in its texts and is picked by the game language.</summary>
public static class LocaleTests
{
    private static readonly StartRefusal Refusal = new(StartProblem.TwoGridsWithTag, Tag: "[M2]", Drills: DrillSide.Down,
        Power: new FlightPower(4185, 1600), Hydrogen: 0.12);

    public static void TheGameLanguagePicksTheTexts()
    {
        string[][] cases =
        {
            new[] { "ru-RU", "ru" }, new[] { "ru", "ru" }, new[] { "cs-CZ", "cs" }, new[] { "de-DE", "de" },
            new[] { "de_AT", "de" }, new[] { "es-ES", "es" }, new[] { "fr-FR", "fr" }, new[] { "it-IT", "it" },
            new[] { "ja-JP", "ja" }, new[] { "ko-KR", "ko" }, new[] { "pl-PL", "pl" }, new[] { "pt-BR", "pt-BR" },
            new[] { "pt-PT", "pt-BR" }, new[] { "tr-TR", "tr" }, new[] { "zh-CN", "zh-Hans" },
            new[] { "zh-Hans", "zh-Hans" }, new[] { "zh-Hans-CN", "zh-Hans" }, new[] { "zh-Hant", "zh-Hant" },
            new[] { "zh-TW", "zh-Hant" }, new[] { "zh-HK", "zh-Hant" }, new[] { "zh", "zh-Hans" },
            new[] { "en-US", "en" }, new[] { "en", "en" }, new[] { "sv-SE", "en" }, new[] { "", "en" },
            new[] { "  ", "en" }, new[] { null, "en" }, new[] { "DE-de", "de" },
        };
        foreach (string[] c in cases)
            Assert.Equal(c[1], UiTexts.For(c[0]).Code, "culture " + (c[0] ?? "null"));
    }

    public static void CurrentFollowsTheGameAndFallsBackToEnglish()
    {
        Assert.Equal("en", UiTexts.Current.Code);
        try
        {
            UiTexts.CultureName = () => "de-DE";
            Assert.Equal("de", UiTexts.Current.Code);
            // GameLanguage turns a game that cannot answer into null.
            UiTexts.CultureName = () => null;
            Assert.Equal("en", UiTexts.Current.Code);
        }
        finally
        {
            UiTexts.CultureName = null;
        }
    }

    public static void EveryLanguageIsListedOnceWithItsOwnCode()
    {
        Assert.Equal(14, UiTexts.All.Count);
        Assert.Equal(14, UiTexts.All.Select(t => t.Code).Distinct().Count());
        Assert.Equal("en", UiTexts.All[0].Code);
        foreach (UiTexts texts in UiTexts.All)
            Assert.True(ReferenceEquals(texts, UiTexts.For(texts.Code)), texts.Code + " is found by its own code");
    }

    public static void EveryTextOfEveryLanguageIsFilled()
    {
        PropertyInfo[] properties = typeof(UiTexts).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string)).ToArray();
        Assert.True(properties.Length > 60, "the texts are found by reflection");
        foreach (UiTexts texts in UiTexts.All)
            foreach (PropertyInfo property in properties)
            {
                string value = (string)property.GetValue(texts);
                Assert.True(!string.IsNullOrWhiteSpace(value), texts.Code + " " + property.Name);
                Assert.True(!value.Contains('{') && !value.Contains('}'), texts.Code + " " + property.Name + " has a brace");
            }
    }

    public static void EveryStartRefusalAndStopReasonIsTranslated()
    {
        UiTexts english = UiTexts.English;
        foreach (UiTexts texts in UiTexts.All.Skip(1))
        {
            foreach (StartProblem problem in Enum.GetValues<StartProblem>())
            {
                StartRefusal refusal = Refusal with { Problem = problem, Missing = ShipDirection.Left };
                string text = texts.Describe(refusal);
                Assert.True(!string.IsNullOrWhiteSpace(text), texts.Code + " refusal " + problem);
                Assert.True(!text.Contains('{') && !text.Contains('}'), texts.Code + " refusal " + problem + ": " + text);
                if (problem != StartProblem.CargoOverMaximum)
                    Assert.True(text != english.Describe(refusal), texts.Code + " refusal " + problem + " is English");
            }
            foreach (StopReason reason in Enum.GetValues<StopReason>())
            {
                string text = texts.Describe(reason, "F3");
                Assert.True(!string.IsNullOrWhiteSpace(text), texts.Code + " stop " + reason);
                Assert.True(!text.Contains('{') && !text.Contains('}'), texts.Code + " stop " + reason + ": " + text);
                // French writes "obstacle" like English.
                Assert.True(text != english.Describe(reason, "F3") || texts.Code == "fr" && reason == StopReason.Obstacle,
                    texts.Code + " stop " + reason + " is English");
            }
            foreach (ShipDirection direction in Enum.GetValues<ShipDirection>())
                Assert.True(texts.Direction(direction) != english.Direction(direction),
                    texts.Code + " direction " + direction);
            foreach (DoneReason reason in Enum.GetValues<DoneReason>())
                Assert.True(!string.IsNullOrWhiteSpace(texts.Describe(reason)), texts.Code + " done " + reason);
        }
    }

    public static void ValuesStayInTheirSentences()
    {
        foreach (UiTexts texts in UiTexts.All)
        {
            string code = texts.Code;
            Assert.True(texts.Battery("85%").Contains("85%"), code + " battery");
            Assert.True(texts.Hydrogen("12%").Contains("12%"), code + " hydrogen");
            Assert.True(texts.InfoNoThrust("XYZ").Contains("XYZ"), code + " no thrust");
            Assert.True(texts.InfoGravityNote("0.50 g").Contains("0.50 g") || texts.InfoGravityNote("0.50 g").Contains("0.50"), code + " gravity note");
            Assert.True(texts.UnloadWaitingBecause("XYZ").Contains("XYZ"), code + " unload because");
            Assert.True(texts.DoneBecause("XYZ").Contains("XYZ"), code + " done because");
            Assert.True(texts.NotReady("XYZ").Contains("XYZ"), code + " not ready");
            Assert.True(texts.Stopped("XYZ").Contains("XYZ"), code + " stopped");
            Assert.True(texts.WaitingFor("Miner [M2]").Contains("Miner [M2]"), code + " waiting for");
            Assert.True(texts.WaitingForOneThatWaits("Miner [M2]").Contains("Miner [M2]"), code + " waiting both");
            Assert.True(texts.ObstacleNamed("Rock").Contains("Rock"), code + " obstacle");
            Assert.True(texts.Describe(Refusal).Contains("[M2]"), code + " two grids shows the tag");
            Assert.True(texts.Describe(StopReason.Emergency, "F3").Contains("F3"), code + " emergency key");
            string hydrogen = texts.Describe(Refusal with { Problem = StartProblem.LowHydrogen });
            Assert.True(hydrogen.Contains("12") && hydrogen.Contains("30"), code + " low hydrogen: " + hydrogen);
            string power = texts.Describe(Refusal with { Problem = StartProblem.LowPower });
            Assert.True(power.Contains("4185") && power.Contains("1600"), code + " low power: " + power);
            string moving = texts.Moving(5, 80) + "|" + texts.Returning(5, 80) + "|" + texts.Drilling(3, 12) + "|" +
                            texts.BackingOut(3, 12) + "|" + texts.Stuck(true, 3, 12) + "|" + texts.Stuck(false, 3, 12);
            Assert.Equal(6, moving.Split('|').Count(part => part.Contains("12") || part.Contains("80")), code + " progress " + moving);
            Assert.True(texts.NeedOfSupply(1600, 4185).Contains("1") && texts.NeedOfSupply(1600, 4185).Contains("4"), code + " need of supply");
            Assert.True(texts.DrillsChoice(DrillSetting.Down) != texts.DrillsChoice(DrillSetting.Front), code + " drills choice");
            Assert.True(texts.InfoThrusters(ThrusterKind.Hydrogen) != texts.InfoThrusters(ThrusterKind.Electric), code + " thrusters");
            Assert.True(texts.Direction(ShipDirection.Left) != texts.Direction(ShipDirection.Right), code + " left and right");
        }
    }

    public static void NumbersFollowTheLanguage()
    {
        Assert.Equal("1 677.5 t", UiTexts.English.TonnesValue(1677.5, 1));
        Assert.Equal("1 677,5 т", UiTexts.Russian.TonnesValue(1677.5, 1));
        Assert.Equal("1 677,5 t", UiTexts.Czech.TonnesValue(1677.5, 1));
        Assert.Equal("1 677,5 t", UiTexts.Polish.TonnesValue(1677.5, 1));
        Assert.Equal("1 677,5 t", UiTexts.French.TonnesValue(1677.5, 1));
        Assert.Equal("1 677,5 t", UiTexts.Spanish.TonnesValue(1677.5, 1));
        Assert.Equal("1.677,5 t", UiTexts.German.TonnesValue(1677.5, 1));
        Assert.Equal("1.677,5 t", UiTexts.Italian.TonnesValue(1677.5, 1));
        Assert.Equal("1.677,5 t", UiTexts.PortugueseBrazil.TonnesValue(1677.5, 1));
        Assert.Equal("1.677,5 t", UiTexts.Turkish.TonnesValue(1677.5, 1));
        Assert.Equal("1,677.5 t", UiTexts.Japanese.TonnesValue(1677.5, 1));
        Assert.Equal("1,677.5 t", UiTexts.Korean.TonnesValue(1677.5, 1));
        Assert.Equal("1,677.5 t", UiTexts.ChineseSimplified.TonnesValue(1677.5, 1));
        Assert.Equal("1,677.5 t", UiTexts.ChineseTraditional.TonnesValue(1677.5, 1));
        Assert.Equal("~2,5 t|~3,9 kt|~8,4 Mt|~130 kt", string.Join("|", UiTexts.German.OreTonnes(2.46),
            UiTexts.German.OreTonnes(3873.4), UiTexts.German.OreTonnes(8_400_000), UiTexts.German.OreTonnes(125000)));
        Assert.Equal("3.9 × 2.5 m", UiTexts.English.AreaValue(3.9, 2.5));
        Assert.Equal("3,9 × 2,5 m", UiTexts.French.AreaValue(3.9, 2.5));
        Assert.Equal("0,50 g", UiTexts.Turkish.GravityValue(0.5));
        Assert.Equal("%85|85 %|85 %|85%", string.Join("|", UiTexts.Turkish.Percent(85), UiTexts.French.Percent(85),
            UiTexts.German.Percent(85), UiTexts.Japanese.Percent(85)));
    }
}
