using ClientPlugin.Flight;
using ClientPlugin.Probe;

namespace LwAutoMiner.Tests;

public static class NameTagsTests
{
    public static void MotherTagsInAnyCase()
    {
        Assert.True(NameTags.IsMother("Test Ship[Big dady]"));
        Assert.True(NameTags.IsMother("[BIG DADY] antenna"));
        Assert.True(NameTags.IsMother("Carrier [i a mama]"));
    }

    public static void BaseAndMotherTagsWithAnId()
    {
        Assert.True(NameTags.IsMother("Station [Base 0001]"));
        Assert.True(NameTags.IsMother("Carrier [mother Alpha]"));
        Assert.True(NameTags.IsMother("[BASE] antenna"));
        Assert.False(NameTags.IsMother("[Basement]"));
        Assert.False(NameTags.IsMother("[Base two words]"));
        Assert.False(NameTags.IsMother("Base 0001"));
    }

    public static void OtherNamesAreNotMothers()
    {
        Assert.False(NameTags.IsMother("Big dady"), "brackets are part of the tag");
        Assert.False(NameTags.IsMother("[Big daddy]"), "the tag is spelled as Lone typed it");
        Assert.False(NameTags.IsMother("Miner [M1]"));
        Assert.False(NameTags.IsMother(""));
    }

    public static void MinerTagIsUpperCaseAndFirstNameWins()
    {
        Assert.Equal("[M1]", NameTags.FindMiner(new[] { "Miner MK-3", "Cockpit [m1]", "Drill [M2]" }));
        Assert.Equal("[M12]", NameTags.FindMiner(new[] { "[M12] Miner", "[M1]" }), "grid name comes first");
    }

    public static void NoMinerTag() =>
        Assert.Equal(null, NameTags.FindMiner(new[] { "M1", "[M]", "[Mx]", "[ M1 ]" }));
}

public static class OreNamesTests
{
    public static void NameFromDefinitionText()
    {
        Assert.Equal("IceOre", OreNames.Short(@"0f0f : Voxels\Materials\IceOre.def"));
        Assert.Equal("CopperOre", OreNames.Short("0f0f : Voxels/Materials/CopperOre.def"));
        Assert.Equal("Silicon", OreNames.Short("Silicon"));
    }

    public static void NoMaterialNoName()
    {
        Assert.Equal(null, OreNames.Short(null));
        Assert.Equal(null, OreNames.Short(""));
    }
}
