using System.IO;
using System.Xml.Serialization;
using ClientPlugin;
using ClientPlugin.Flight;
using ClientPlugin.Settings;

namespace LwAutoMiner.Tests;

public static class SettingsTests
{
    public static void TheDefaultsAreF3ThirtyCellsAndNinetyPercent()
    {
        Config config = new();
        Assert.Equal(30, config.MinLineCells, "cells");
        Assert.Equal(90, config.LineSpacingPercent, "spacing");
        Assert.Equal("F3", config.StopKey.Name, "key");
        Assert.Equal("F3", KeySettings.EmergencyStopName, "key in texts");
        Assert.True(LineSettings.Default.SpacingShare == 0.90, "share");
    }

    public static void TheDeveloperToolsAreOffUntilConfigXmlSwitchesThemOn()
    {
        Assert.True(!new Config().Diagnostics, "off for players");
        XmlSerializer serializer = new(typeof(Config));
        using StringWriter writer = new();
        serializer.Serialize(writer, new Config { Diagnostics = true });
        Assert.True(writer.ToString().Contains("<Diagnostics>true</Diagnostics>"), "written");
        using StringReader reader = new(writer.ToString());
        Assert.True(((Config)serializer.Deserialize(reader))!.Diagnostics, "read back");
        using StringReader old = new("<Config><MinLineCells>20</MinLineCells></Config>");
        Assert.True(!((Config)serializer.Deserialize(old))!.Diagnostics, "a file from an older version stays off");
    }

    public static void ValuesAreKeptInRange()
    {
        Config config = new() { MinLineCells = 0, LineSpacingPercent = 100 };
        Assert.Equal(1, config.MinLineCells, "lowest cells");
        Assert.Equal(90, config.LineSpacingPercent, "widest spacing");
        config.MinLineCells = 900;
        config.LineSpacingPercent = 10;
        Assert.Equal(500, config.MinLineCells, "most cells");
        Assert.Equal(50, config.LineSpacingPercent, "narrowest spacing");
    }

    public static void ThereIsAlwaysAStopKey()
    {
        Config config = new() { StopKey = new Binding(0x50, ctrl: true) };
        Assert.Equal("Ctrl+P", config.StopKey.Name, "chosen");
        config.StopKey = new Binding();
        Assert.Equal("F3", config.StopKey.Name, "cleared");
        config.StopKey = new Binding(0, shift: true);
        Assert.Equal("F3", config.StopKey.Name, "a modifier alone");
    }

    public static void TheSettingsComeBackFromTheFile()
    {
        XmlSerializer serializer = new(typeof(Config));
        using StringWriter writer = new();
        serializer.Serialize(writer, new Config
        {
            MinLineCells = 15, LineSpacingPercent = 75, StopKey = new Binding(0x7A, alt: true, shift: true)
        });
        using StringReader reader = new(writer.ToString());
        Config read = (Config)serializer.Deserialize(reader);
        Assert.Equal(15, read!.MinLineCells, "cells");
        Assert.Equal(75, read.LineSpacingPercent, "spacing");
        Assert.Equal("Alt+Shift+F11", read.StopKey.Name, "key");
    }
}
