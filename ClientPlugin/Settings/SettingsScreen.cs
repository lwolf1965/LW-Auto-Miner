// From CometWorks/client2-plugin-template (MIT, (c) 2026 Viktor Ferenczi). LW Auto Miner: typed, with its own rows,
// and only as high as they need.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using ClientPlugin.Tools;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.UI.Screens;
using Button = Avalonia.Controls.Button;

namespace ClientPlugin.Settings;

/// <summary>The settings dialog. Same look as LW Build Planner's settings. Saved when it closes.</summary>
internal sealed class SettingsScreen : ScreenView
{
    private const double DialogWidth = 760, DialogHeight = 360;

    public SettingsScreen() => Build();

    public static void Open()
    {
        SharedUIComponent sharedUi = GameAccess.GetSharedUI();
        if (sharedUi == null)
        {
            FlightLog.Warn("SETTINGS the game UI is not available");
            return;
        }
        sharedUi.CreateScreen<SettingsScreen>(new SettingsScreenViewModel(Save), showCursor: true);
    }

    private static void Save()
    {
        ConfigStorage.Save(Config.Current);
        FlightLog.Info($"SETTINGS saved: {Config.Current.Describe()}");
    }

    private static StackPanel Rows()
    {
        Config config = Config.Current;
        StackPanel rows = new()
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(12, 0, 12, 0),
            [TextElement.FontSizeProperty] = 18d
        };
        rows.Children.Add(SettingsRows.SliderRow(UiTexts.Current.SettingsMinCells,
            LineSettings.MinCellsLow, LineSettings.MinCellsHigh, config.MinLineCells, value =>
            {
                config.MinLineCells = value;
                config.Apply();
            }));
        rows.Children.Add(SettingsRows.SliderRow(UiTexts.Current.SettingsSpacing,
            LineSettings.SpacingLow, LineSettings.SpacingHigh, config.LineSpacingPercent, value =>
            {
                config.LineSpacingPercent = value;
                config.Apply();
            }));
        rows.Children.Add(SettingsRows.KeyRow(UiTexts.Current.SettingsStopKey, () => config.StopKey, binding =>
        {
            config.StopKey = binding;
            config.Apply();
        }));
        return rows;
    }

    private void Build()
    {
        TextBlock title = new()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 25,
            Foreground = Brushes.White,
            Text = UiTexts.Current.SettingsTitle
        };

        Button close = new()
        {
            Width = 40,
            Height = 40,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = "X"
        };
        close.Click += (_, _) => Dispose();

        Grid titleBar = new();
        titleBar.Children.Add(title);
        titleBar.Children.Add(close);

        Separator separator = new()
        {
            Background = new SolidColorBrush(Color.FromRgb(77, 99, 96)),
            Margin = new Thickness(0, 16, 0, 0)
        };

        ScrollViewer scroll = new()
        {
            Content = Rows(),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(Color.FromArgb(96, 41, 54, 62)),
            Margin = new Thickness(0, 16, 0, 0)
        };

        Grid layout = new() { Margin = new Thickness(30), RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        Grid.SetRow(titleBar, 0);
        Grid.SetRow(separator, 1);
        Grid.SetRow(scroll, 2);
        layout.Children.Add(titleBar);
        layout.Children.Add(separator);
        layout.Children.Add(scroll);

        Border border = new()
        {
            Background = new SolidColorBrush(Color.FromArgb(96, 37, 47, 53)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(96, 66, 77, 99)),
            BorderThickness = new Thickness(1.5),
            Width = DialogWidth,
            Height = DialogHeight,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = layout
        };

        Grid root = new()
        {
            Background = new SolidColorBrush(Color.FromArgb(0x80, 0x00, 0x00, 0x00)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        root.Children.Add(border);

        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        Content = root;
    }
}
