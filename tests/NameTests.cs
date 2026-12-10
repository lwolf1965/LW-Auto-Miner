using ClientPlugin.Flight;
using ClientPlugin.Probe;

namespace LwAutoMiner.Tests;

public static class NameTagsTests
{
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
