using System;
using ClientPlugin.Flight;

namespace LwAutoMiner.Tests;

public static class GameReadTests
{
    public static void AValueIsGiven()
    {
        Assert.True(GameRead.Try(() => 42, out int value), "read");
        Assert.True(value == 42, "value");
    }

    public static void ANullReferenceFromTheGameIsNothingYet()
    {
        // 7 Dec 20:27:57, M1: GetWorldTransform threw right after a world load.
        Assert.True(!GameRead.Try<int>(() => throw new NullReferenceException(), out int value), "not read");
        Assert.True(value == 0, "default value");
    }

    public static void OtherErrorsAreNotHidden()
    {
        bool thrown = false;
        try
        {
            GameRead.Try<int>(() => throw new InvalidOperationException(), out _);
        }
        catch (InvalidOperationException)
        {
            thrown = true;
        }
        Assert.True(thrown, "other errors pass through");
    }
}
