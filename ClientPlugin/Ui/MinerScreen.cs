using Keen.Game2.Client.UI.Library;
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using ClientPlugin.Tools;
using Keen.VRage.UI.Screens;

namespace ClientPlugin.Ui;

/// <summary>
/// Miner (status below) | Resources | Cargo | Drills | Ore | Start | Dock | Stop; one card per miner in a scrolling list, buttons
/// below. Colours, cards and sizes are those of LW Build Planner's window.
/// </summary>
internal sealed class MinerScreen : ScreenView
{
    /// <summary>
    /// A column is at least this wide and grows with its widest text, in every grid alike, so longer words of another
    /// language fit. The miner column has the status below the name.
    /// </summary>
    private static readonly (string Group, double MinWidth)[] Columns =
    {
        ("Miner", 340), ("Resources", 150), ("Cargo", 110), ("Drills", DrillsWidth + 10), ("Ore", OreWidth + 10),
        ("Start", 90), ("Dock", 90), ("Stop", 90)
    };

    /// <summary>A longer name or status wraps.</summary>
    private const double MinerMaxWidth = 480;

    private const double TitleSize = 21, TextSize = 15, SmallTextSize = 13, NameSize = 16;
    private const double ControlHeight = 32;
    /// <summary>
    /// The ore dropdown never changes its size: this holds the longest row at this text size
    /// ("Magnesium · 9999 m · ~99 000 t"). A longer one, as in another language, is cut with "…".
    /// </summary>
    private const double OreWidth = 290;
    /// <summary>Holds "Drills: Down" with the arrow.</summary>
    private const double DrillsWidth = 150;
    private const double LockedOpacity = 0.6;                                // the drills choice during a flight
    private const double ListSide = 8;                                       // left and right of the cards
    private const double CardEdgeWidth = 1, CardSide = 12;

    private static readonly IBrush Head = Brush(255, 140, 200, 220);
    private static readonly IBrush Dim = Brush(255, 160, 170, 175);
    private static readonly IBrush Bad = Brush(255, 255, 110, 100);
    private static readonly IBrush Warn = Brush(255, 255, 200, 90);
    private static readonly IBrush Good = Brush(255, 130, 220, 140);
    private static readonly IBrush ListBack = Brush(96, 41, 54, 62);
    private static readonly IBrush CardBack = Brush(120, 22, 30, 36);
    private static readonly IBrush CardEdge = Brush(150, 70, 96, 116);
    private static bool open;

    private readonly StackPanel rowsPanel = new() { Spacing = 6, Margin = new Thickness(ListSide, 6) };
    private readonly Dictionary<string, Row> rows = new();
    private string rowKeys = "";
    private Button dockAll, stopAll;

    /// <summary>May be called from any thread.</summary>
    public static void Open() => Dispatcher.UIThread.Post(() =>
    {
        if (open) return;
        try
        {
            SharedUIComponent sharedUi = GameAccess.GetSharedUI();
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

    public MinerScreen()
    {
        MinerTip.Log = FlightLog.Info;
        Build();
    }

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
            IReadOnlyList<MinerRow> data = FlightControl.Rows;
            string keys = data == null ? "" : data.Count == 0 ? "none" : string.Join('|', data.Select(r => r.Key + r.Name));
            if (keys != rowKeys)
            {
                rowKeys = keys;
                rows.Clear();
                rowsPanel.Children.Clear();
                if (data is { Count: 0 }) rowsPanel.Children.Add(Text(UiTexts.Current.NoMiners, TextSize, Dim));
                foreach (MinerRow miner in data ?? Array.Empty<MinerRow>())
                {
                    Row row = new(miner.Key);
                    rows[miner.Key] = row;
                    rowsPanel.Children.Add(row.Card);
                }
            }
            foreach (MinerRow miner in data ?? Array.Empty<MinerRow>())
                if (rows.TryGetValue(miner.Key, out Row row)) row.Show(miner);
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
        TextBlock title = Text(UiTexts.PluginTitle, TitleSize);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        Grid header = Header();
        Border list = List();
        StackPanel footer = Footer();

        StackPanel layout = new() { Margin = new Thickness(16), Spacing = 12 };
        Grid.SetIsSharedSizeScope(layout, true); // header and rows share the column widths; set before they are added
        layout.Children.Add(title);
        layout.Children.Add(header);
        layout.Children.Add(list);
        layout.Children.Add(footer);

        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        Content = Window(layout);
    }

    private static Grid Header()
    {
        UiTexts texts = UiTexts.Current;
        Grid header = NewGrid();
        header.Margin = new Thickness(ListSide + CardEdgeWidth + CardSide, 0, 0, 0); // above the text in the cards
        // The drill setting needs no heading: its lines say what they are.
        string[] names = { texts.MinerColumn, texts.ResourcesColumn, texts.CargoColumn, "", texts.OreColumn };
        for (int i = 0; i < names.Length; i++)
        {
            TextBlock heading = Text(names[i], TextSize, Head);
            heading.FontWeight = FontWeight.Bold;
            Add(header, heading, i);
        }
        return header;
    }

    private Border List()
    {
        ScrollViewer list = new()
        {
            Content = rowsPanel,
            MaxHeight = 460,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            // The bar is always there and full width, also while all miners fit.
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            AllowAutoHide = false,
        };
        // The background is on a border: not every theme draws a scroll viewer's own.
        return new Border { Background = ListBack, Child = list };
    }

    private StackPanel Footer()
    {
        UiTexts texts = UiTexts.Current;
        dockAll = NewButton(texts.DockAllButton, 110);
        dockAll.IsEnabled = false;
        dockAll.Click += (_, _) => FlightControl.RequestDockAll();
        stopAll = NewButton(texts.StopAllButton, 110);
        stopAll.IsEnabled = false;
        stopAll.Click += (_, _) => FlightControl.RequestStopAll();
        Button close = NewButton(texts.CloseButton, 110);
        close.Click += (_, _) => Dispose();

        StackPanel footer = new() { Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(dockAll);
        footer.Children.Add(stopAll);
        footer.Children.Add(close);
        return footer;
    }

    /// <summary>The framed window in the middle of the darkened screen.</summary>
    private static Grid Window(Control content)
    {
        Border border = new()
        {
            Background = new SolidColorBrush(Color.FromArgb(230, 37, 47, 53)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(160, 66, 77, 99)),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = content,
        };
        Grid root = new() { Background = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)) };
        root.Children.Add(border);
        return root;
    }

    private static IBrush Brush(byte alpha, byte red, byte green, byte blue) =>
        new ImmutableSolidColorBrush(Color.FromArgb(alpha, red, green, blue));

    private static Grid NewGrid()
    {
        Grid grid = new();
        foreach ((string group, double minWidth) in Columns)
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
        FontSize = TextSize,
        MinWidth = minWidth,
        HorizontalAlignment = HorizontalAlignment.Center,
        Height = ControlHeight,
        MinHeight = 0, // the game's button style has a minimum height of its own
        Padding = new Thickness(12, 2),
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private sealed class Row
    {
        public readonly Border Card;
        private readonly TextBlock name = Text("", NameSize);
        // The tooltip hangs on this, not on the name: it would take over the name's underline.
        private readonly Border nameHover = new() { HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock status = Text("", SmallTextSize, Dim);
        private readonly TextBlock battery = Text("", SmallTextSize);
        private readonly TextBlock hydrogen = Text("", SmallTextSize);
        private readonly TextBlock cargo = Text("", TextSize);
        private readonly ComboBox ore = new()
        {
            Width = OreWidth, Height = ControlHeight, MinHeight = 0, FontSize = TextSize,
            Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(12, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center,
            // Sets the text size of the open list too, whatever the game's style gives its items.
            ItemTemplate = new FuncDataTemplate<OreItem>((item, _) => OreLine(item)),
        };
        private readonly ComboBox drills = new()
        {
            Width = DrillsWidth, Height = ControlHeight, MinHeight = 0, FontSize = TextSize,
            Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(12, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center,
            ItemTemplate = new FuncDataTemplate<DrillSetting>((setting, _) => new TextBlock
                { Text = UiTexts.Current.DrillsChoice(setting), FontSize = TextSize }),
        };
        private readonly Button start = NewButton(UiTexts.Current.StartButton, 80);
        private readonly Button dock = NewButton(UiTexts.Current.DockButton, 80);
        private readonly Button stop = NewButton(UiTexts.Current.StopButton, 80);
        private readonly MinerTip tip = new();
        private bool filling, mining, canStart;

        /// <summary>Last picked ore marker per miner, until the world is loaded again. UI thread only.</summary>
        private static readonly Dictionary<string, OreTarget> Picked = new();

        private readonly string key;

        public Row(string key)
        {
            this.key = key;
            name.MaxWidth = status.MaxWidth = MinerMaxWidth;
            // Underlined: the mouse over the name shows the miner's data. Only the name itself, not the whole column.
            name.TextDecorations = TextDecorations.Underline;
            nameHover.Background = Brushes.Transparent; // the gaps between letters count as the name too
            nameHover.Child = name;
            Wire();
            Card = NewCard();
        }

        private void Wire()
        {
            start.Margin = dock.Margin = stop.Margin = new Thickness(5, 0);
            start.IsEnabled = dock.IsEnabled = stop.IsEnabled = false;
            start.Click += (_, _) =>
            {
                if (ore.SelectedItem is not OreItem { Point: { } selected }) return;
                start.IsEnabled = false;
                FlightControl.RequestStart(key, selected.Target);
            };
            dock.Click += (_, _) => FlightControl.RequestDock(key);
            foreach (DrillSetting setting in Enum.GetValues<DrillSetting>()) drills.Items.Add(setting);
            drills.SelectionChanged += (_, _) =>
            {
                if (filling || drills.SelectedItem is not DrillSetting setting) return;
                FlightControl.RequestDrills(key, setting);
            };
            stop.Click += (_, _) => FlightControl.RequestStop(key);
            ore.SelectionChanged += (_, _) =>
            {
                if (filling || mining || ore.SelectedItem is not OreItem { Point: { } value }) return;
                Picked[key] = value.Target;
                ShowStart();
            };
        }

        private Border NewCard()
        {
            Grid columns = NewGrid();
            Add(columns, Stacked(nameHover, status), 0);
            Add(columns, Stacked(battery, hydrogen), 1);
            Add(columns, cargo, 2);
            Add(columns, drills, 3);
            Add(columns, ore, 4);
            Add(columns, start, 5);
            Add(columns, dock, 6);
            Add(columns, stop, 7);
            return new Border
            {
                Child = columns,
                Padding = new Thickness(CardSide, 8),
                CornerRadius = new CornerRadius(6),
                Background = CardBack,
                BorderBrush = CardEdge,
                BorderThickness = new Thickness(CardEdgeWidth),
            };
        }

        private static StackPanel Stacked(Control top, Control bottom)
        {
            StackPanel panel = new() { VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(top);
            panel.Children.Add(bottom);
            return panel;
        }

        public void Show(MinerRow miner)
        {
            // The grid name usually carries the tag already.
            Set(name, miner.Name.Contains(miner.Tag, StringComparison.OrdinalIgnoreCase) ? miner.Name : $"{miner.Tag} {miner.Name}");
            Set(status, miner.Status);
            (IBrush nameColor, IBrush statusColor) = miner.Tone switch
            {
                StatusTone.Working => (Good, Good),
                StatusTone.Waiting => (Warn, Warn),
                StatusTone.Problem => (Bad, Bad),
                _ => (Brushes.White, Dim)
            };
            SetColor(name, nameColor);
            SetColor(status, statusColor);
            tip.Show(nameHover, miner.Info);
            Set(battery, UiTexts.Current.Battery(miner.Battery));
            Set(hydrogen, UiTexts.Current.Hydrogen(miner.Hydrogen));
            Set(cargo, miner.Cargo);
            SetColor(cargo, miner.CargoOver ? Bad : Brushes.White); // red: over the safe maximum
            if (dock.IsEnabled != miner.CanDock) dock.IsEnabled = miner.CanDock;
            if (stop.IsEnabled != miner.CanStop) stop.IsEnabled = miner.CanStop;

            ShowDrills(miner);

            canStart = miner.CanStart;
            ShowOres(miner);
            ShowStart();
        }

        /// <summary>
        /// Locked during a flight: it is set before Start. Dimmed, not disabled: the game's disabled style
        /// paints the chosen text almost invisible, and the player wants to see which side is selected.
        /// </summary>
        private void ShowDrills(MinerRow miner)
        {
            bool locked = miner.CanStop;
            if (drills.IsHitTestVisible == locked)
            {
                drills.IsHitTestVisible = !locked;
                drills.Focusable = !locked;
                drills.Opacity = locked ? LockedOpacity : 1;
                if (locked) drills.IsDropDownOpen = false;
            }
            if (drills.IsDropDownOpen || drills.SelectedItem is DrillSetting shown && shown == miner.Drills) return;
            filling = true; // changes made here are not the player's pick
            drills.SelectedItem = miner.Drills;
            filling = false;
        }

        /// <summary>Also greyed with no marker to pick, and while the picked one is used by another miner.</summary>
        private void ShowStart()
        {
            bool enabled = canStart && ore.SelectedItem is OreItem { Point: { UsedBy: null } };
            if (start.IsEnabled != enabled) start.IsEnabled = enabled;
        }

        private void ShowOres(MinerRow miner)
        {
            mining = miner.Mining != null;
            // During a flight it shows what is being mined: readable, not greyed, but it cannot be opened (the pick
            // would be ignored). Greyed only with nothing to show.
            bool canPick = !mining && miner.Ores.Count > 0;
            if (ore.IsEnabled != (mining || canPick)) ore.IsEnabled = mining || canPick;
            if (ore.IsHitTestVisible != canPick) ore.IsHitTestVisible = canPick;
            if (ore.Focusable != canPick) ore.Focusable = canPick;
            if (mining && ore.IsDropDownOpen) ore.IsDropDownOpen = false;
            // The distances change while the ships move: an open list is left alone.
            if (ore.IsDropDownOpen) return;

            OreTarget? picked = Picked.TryGetValue(key, out OreTarget last) ? last : null;
            (IReadOnlyList<OreItem> items, int index) = OreChoice.For(miner.Ores, miner.Mining, picked);
            filling = true; // changes made here are not the player's pick
            // Rebuilt only when a text or a marker changed, not for every new object.
            if (!items.Select(Shown).SequenceEqual(ore.Items.OfType<OreItem>().Select(Shown)))
            {
                ore.Items.Clear();
                foreach (OreItem item in items) ore.Items.Add(item);
            }
            if (ore.SelectedIndex != index) ore.SelectedIndex = index;
            filling = false;
        }

        private static (string, OreTarget?, bool) Shown(OreItem item) => (item.Text, item.Point?.Target, item.Used);

        /// <summary>Only a used marker gets a colour of its own: the others keep that of the game's style.</summary>
        private static TextBlock OreLine(OreItem item)
        {
            TextBlock line = new() { Text = item?.Text, FontSize = TextSize, TextTrimming = TextTrimming.CharacterEllipsis };
            if (item is { Used: true }) line.Foreground = Warn;
            return line;
        }

        private static void SetColor(TextBlock block, IBrush color)
        {
            if (!ReferenceEquals(block.Foreground, color)) block.Foreground = color;
        }

        private static void Set(TextBlock block, string text)
        {
            if (block.Text != text) block.Text = text;
        }
    }
}
