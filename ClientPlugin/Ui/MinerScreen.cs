using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using ClientPlugin.Tools;
using Keen.VRage.UI.Screens;

namespace ClientPlugin.Ui;

/// <summary>Miner (status below) | Resources | Cargo | Ore | Start | Dock | Stop; buttons below the rows.</summary>
internal sealed class MinerScreen : ScreenView
{
    /// <summary>
    /// A column is at least this wide and grows with its widest text, in every grid alike, so longer words of another
    /// language fit. The miner column has the status below the name.
    /// </summary>
    private static readonly (string Group, double MinWidth)[] Columns =
        { ("Miner", 340), ("Resources", 150), ("Cargo", 110), ("Ore", 160), ("Start", 90), ("Dock", 90), ("Stop", 90) };

    /// <summary>A longer name or status wraps.</summary>
    private const double MinerMaxWidth = 480;

    private static readonly IBrush WaitingBrush = new ImmutableSolidColorBrush(
        Color.FromRgb(StatusLights.Waiting.Red, StatusLights.Waiting.Green, StatusLights.Waiting.Blue));
    private static bool open;

    private readonly StackPanel rowsPanel = new() { Spacing = 8 };
    private readonly Dictionary<string, Row> rows = new();
    private string rowKeys = "";
    private Button dockAll, stopAll;

    /// <summary>May be called from any thread.</summary>
    public static void Open() => Dispatcher.UIThread.Post(() =>
    {
        if (open) return;
        try
        {
            var sharedUi = GameAccess.GetSharedUI();
            if (sharedUi == null)
            {
                FlightLog.Warn("Dialog: shared UI not available.");
                return;
            }
            FlightControl.KeepRowsFresh();
            sharedUi.CreateScreen<MinerScreen>(new MinerScreenViewModel(), showCursor: true);
            open = true;
        }
        catch (Exception e)
        {
            FlightLog.Error("Dialog could not be opened: " + e);
        }
    });

    public MinerScreen() => Build();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is not MinerScreenViewModel model) return;
        open = true;
        model.Refresh = Refresh;
        model.Closed = () => open = false;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        open = false;
    }

    private void Refresh()
    {
        try
        {
            FlightControl.KeepRowsFresh();
            var data = FlightControl.Rows;
            var keys = data == null ? "" : data.Count == 0 ? "none" : string.Join('|', data.Select(r => r.Tag + r.Name));
            if (keys != rowKeys)
            {
                rowKeys = keys;
                rows.Clear();
                rowsPanel.Children.Clear();
                if (data is { Count: 0 }) rowsPanel.Children.Add(Text(UiTexts.Current.NoMiners, 15, Brushes.LightGray));
                foreach (var miner in data ?? Array.Empty<MinerRow>())
                {
                    var row = new Row(miner.Tag);
                    rows[miner.Tag] = row;
                    rowsPanel.Children.Add(row.Panel);
                }
            }
            foreach (var miner in data ?? Array.Empty<MinerRow>())
                if (rows.TryGetValue(miner.Tag, out var row)) row.Show(miner);
            if (dockAll.IsEnabled != FlightControl.CanDockAny) dockAll.IsEnabled = FlightControl.CanDockAny;
            if (stopAll.IsEnabled != FlightControl.CanStopAny) stopAll.IsEnabled = FlightControl.CanStopAny;
        }
        catch (Exception e)
        {
            FlightLog.Error("Dialog refresh failed: " + e);
        }
    }

    private void Build()
    {
        var texts = UiTexts.Current;
        var title = Text(UiTexts.PluginTitle, 25);
        title.HorizontalAlignment = HorizontalAlignment.Center;

        var header = NewGrid();
        string[] names = { texts.MinerColumn, texts.ResourcesColumn, texts.CargoColumn, texts.OreColumn };
        for (var i = 0; i < names.Length; i++) Add(header, Text(names[i], 15, Brushes.LightGray), i);

        dockAll = NewButton(texts.DockAllButton, 130);
        dockAll.IsEnabled = false;
        dockAll.Click += (_, _) => FlightControl.RequestDockAll();
        stopAll = NewButton(texts.StopAllButton, 130);
        stopAll.IsEnabled = false;
        stopAll.Click += (_, _) => FlightControl.RequestStopAll();
        var close = NewButton(texts.CloseButton, 130);
        close.Click += (_, _) => Dispose();
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(dockAll);
        footer.Children.Add(stopAll);
        footer.Children.Add(close);

        var layout = new StackPanel { Margin = new Thickness(24), Spacing = 14 };
        Grid.SetIsSharedSizeScope(layout, true); // header and rows share the column widths; set before they are added
        layout.Children.Add(title);
        layout.Children.Add(header);
        layout.Children.Add(new ScrollViewer { Content = rowsPanel, MaxHeight = 460 });
        layout.Children.Add(footer);

        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(230, 37, 47, 53)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(160, 66, 77, 99)),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = layout,
        };
        var root = new Grid { Background = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)) };
        root.Children.Add(border);

        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        Content = root;
    }

    private static Grid NewGrid()
    {
        var grid = new Grid();
        foreach (var (group, minWidth) in Columns)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = group, MinWidth = minWidth });
        return grid;
    }

    private static void Add(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static TextBlock Text(string text, double size, IBrush brush = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = brush ?? Brushes.White,
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 8, 0),
    };

    private static Button NewButton(string text, double minWidth) => new()
    {
        Content = text,
        MinWidth = minWidth,
        HorizontalAlignment = HorizontalAlignment.Center,
        Height = 36,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private sealed class Row
    {
        public readonly Grid Panel = NewGrid();
        private readonly TextBlock name = Text("", 17);
        private readonly TextBlock status = Text("", 13, Brushes.LightGray);
        private readonly TextBlock battery = Text("", 13);
        private readonly TextBlock hydrogen = Text("", 13);
        private readonly TextBlock cargo = Text("", 15);
        private readonly ComboBox ore = new()
            { MinWidth = 150, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly Button start = NewButton(UiTexts.Current.StartButton, 80);
        private readonly Button dock = NewButton(UiTexts.Current.DockButton, 80);
        private readonly Button stop = NewButton(UiTexts.Current.StopButton, 80);
        private string oreKeys;
        private bool filling, mining;

        /// <summary>Last picked ore per miner tag, until the game closes. UI thread only.</summary>
        private static readonly Dictionary<string, string> Picked = new();

        private readonly string tag;

        public Row(string tag)
        {
            name.MaxWidth = status.MaxWidth = MinerMaxWidth;
            start.Margin = dock.Margin = stop.Margin = new Thickness(5, 0);
            start.IsEnabled = dock.IsEnabled = stop.IsEnabled = false;
            start.Click += (_, _) =>
            {
                if (ore.SelectedItem is not OreName selected) return;
                start.IsEnabled = false;
                FlightControl.RequestStart(tag, selected.Key);
            };
            dock.Click += (_, _) => FlightControl.RequestDock(tag);
            stop.Click += (_, _) => FlightControl.RequestStop(tag);
            ore.SelectionChanged += (_, _) =>
            {
                if (!filling && !mining && ore.SelectedItem is OreName value && value != OreChoice.None)
                    Picked[tag] = value.Key;
            };
            this.tag = tag;

            var miner = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            miner.Children.Add(name);
            miner.Children.Add(status);
            var resources = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            resources.Children.Add(battery);
            resources.Children.Add(hydrogen);

            Add(Panel, miner, 0);
            Add(Panel, resources, 1);
            Add(Panel, cargo, 2);
            Add(Panel, ore, 3);
            Add(Panel, start, 4);
            Add(Panel, dock, 5);
            Add(Panel, stop, 6);
        }

        public void Show(MinerRow miner)
        {
            // The grid name usually carries the tag already.
            Set(name, miner.Name.Contains(miner.Tag, StringComparison.OrdinalIgnoreCase) ? miner.Name : $"{miner.Tag} {miner.Name}");
            Set(status, miner.Status);
            var statusColor = miner.Tone switch
            {
                StatusTone.Waiting => WaitingBrush,
                StatusTone.Failed => Brushes.Red,
                _ => Brushes.LightGray
            };
            if (!ReferenceEquals(status.Foreground, statusColor)) status.Foreground = statusColor;
            Set(battery, UiTexts.Current.Battery(miner.Battery));
            Set(hydrogen, UiTexts.Current.Hydrogen(miner.Hydrogen));
            Set(cargo, miner.Cargo);
            var cargoColor = miner.CargoOver ? Brushes.Red : Brushes.White; // red: over the safe maximum
            if (!ReferenceEquals(cargo.Foreground, cargoColor)) cargo.Foreground = cargoColor;
            if (start.IsEnabled != miner.CanStart) start.IsEnabled = miner.CanStart;
            if (dock.IsEnabled != miner.CanDock) dock.IsEnabled = miner.CanDock;
            if (stop.IsEnabled != miner.CanStop) stop.IsEnabled = miner.CanStop;

            mining = miner.MiningOre != null;
            var (items, index) = OreChoice.For(miner.Ores, miner.MiningOre, Picked.GetValueOrDefault(tag));
            var keys = string.Join('|', items.Select(i => i.Key + "=" + i.Label));
            filling = true; // changes made here are not the player's pick
            if (keys != oreKeys)
            {
                oreKeys = keys;
                ore.Items.Clear();
                foreach (var item in items) ore.Items.Add(item);
            }
            if (ore.SelectedIndex != index) ore.SelectedIndex = index;
            filling = false;
            // Closed during a flight (the pick would be ignored) and when there is nothing to pick.
            var canPick = !mining && miner.Ores.Count > 0;
            if (ore.IsEnabled != canPick) ore.IsEnabled = canPick;
        }

        private static void Set(TextBlock block, string text)
        {
            if (block.Text != text) block.Text = text;
        }
    }
}
