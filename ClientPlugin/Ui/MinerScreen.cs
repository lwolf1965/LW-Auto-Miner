using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using ClientPlugin.Tools;
using Keen.VRage.UI.Screens;

namespace ClientPlugin.Ui;

/// <summary>Miner (status below) | Resources | Cargo | Ore | Start | Stop; footer Stop all, Close.</summary>
internal sealed class MinerScreen : ScreenView
{
    private const string Columns = "260,150,110,160,90,90";
    private static bool open;

    private readonly StackPanel rowsPanel = new() { Spacing = 8 };
    private readonly Dictionary<string, Row> rows = new();
    private string rowKeys = "";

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
            var keys = string.Join('|', data.Select(r => r.Tag + r.Name));
            if (keys != rowKeys)
            {
                rowKeys = keys;
                rows.Clear();
                rowsPanel.Children.Clear();
                foreach (var miner in data)
                {
                    var row = new Row(miner.Tag);
                    rows[miner.Tag] = row;
                    rowsPanel.Children.Add(row.Panel);
                }
            }
            foreach (var miner in data)
                if (rows.TryGetValue(miner.Tag, out var row)) row.Show(miner);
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

        var stopAll = NewButton(texts.StopAllButton, 130);
        stopAll.Click += (_, _) => FlightControl.RequestStopAll();
        var close = NewButton(texts.CloseButton, 130);
        close.Click += (_, _) => Dispose();
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(stopAll);
        footer.Children.Add(close);

        var layout = new StackPanel { Margin = new Thickness(24), Spacing = 14 };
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

    private static Grid NewGrid() => new() { ColumnDefinitions = new ColumnDefinitions(Columns) };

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

    private static Button NewButton(string text, double width) => new()
    {
        Content = text,
        Width = width,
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
        private readonly ComboBox ore = new() { Width = 150, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button start = NewButton(UiTexts.Current.StartButton, 80);
        private readonly Button stop = NewButton(UiTexts.Current.StopButton, 80);
        private string oreKeys;
        private bool filling, mining;

        /// <summary>Last picked ore per miner tag, until the game closes. UI thread only.</summary>
        private static readonly Dictionary<string, string> Picked = new();

        private readonly string tag;

        public Row(string tag)
        {
            start.IsEnabled = false;
            start.Click += (_, _) =>
            {
                if (ore.SelectedItem is not string selected) return;
                start.IsEnabled = false;
                FlightControl.RequestStart(tag, selected);
            };
            stop.Click += (_, _) => FlightControl.RequestStop(tag);
            ore.SelectionChanged += (_, _) =>
            {
                if (!filling && !mining && ore.SelectedItem is string value && value != OreChoice.None) Picked[tag] = value;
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
            Add(Panel, stop, 5);
        }

        public void Show(MinerRow miner)
        {
            // The grid name usually carries the tag already.
            Set(name, miner.Name.Contains(miner.Tag, StringComparison.OrdinalIgnoreCase) ? miner.Name : $"{miner.Tag} {miner.Name}");
            Set(status, miner.Status);
            Set(battery, UiTexts.Current.Battery(miner.Battery));
            Set(hydrogen, UiTexts.Current.Hydrogen(miner.Hydrogen));
            Set(cargo, miner.Cargo);
            var cargoColor = miner.CargoOver ? Brushes.Red : Brushes.White; // red: over the safe maximum
            if (!ReferenceEquals(cargo.Foreground, cargoColor)) cargo.Foreground = cargoColor;
            if (start.IsEnabled != miner.CanStart) start.IsEnabled = miner.CanStart;

            mining = miner.MiningOre != null;
            var (items, index) = OreChoice.For(miner.Ores, miner.MiningOre, Picked.GetValueOrDefault(tag));
            var keys = string.Join('|', items);
            filling = true; // changes made here are not the player's pick
            if (keys != oreKeys)
            {
                oreKeys = keys;
                ore.Items.Clear();
                foreach (var item in items) ore.Items.Add(item);
            }
            if (ore.SelectedIndex != index) ore.SelectedIndex = index;
            filling = false;
        }

        private static void Set(TextBlock block, string text)
        {
            if (block.Text != text) block.Text = text;
        }
    }
}
