using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using ClientPlugin.Flight;
using ClientPlugin.Localization;
using ClientPlugin.Tools;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.UI.Screens;

namespace ClientPlugin.Ui;

/// <summary>
/// One miner's own dialog, opened by a click on its name: all its data as in the tooltip, and the settings that belong
/// to the miner (which way its drills look, its line spacing or the plugin's). Apply keeps them, Cancel leaves them.
/// During a flight they are shown but cannot be changed: they count from the next trip.
/// </summary>
internal sealed class MinerSetupScreen : ScreenView
{
    private const double TitleSize = 17, TextSize = 12, HeadSize = 13, ControlHeight = 26, SliderWidth = 200;
    private const double LockedOpacity = 0.6;
    private const double InfoMaxHeight = 420;

    private static readonly IBrush Head = Brush(255, 140, 200, 220);
    private static readonly IBrush Dim = Brush(255, 160, 170, 175);
    private static readonly IBrush Warn = Brush(255, 255, 200, 90);
    private static readonly IBrush CardBack = Brush(120, 22, 30, 36);
    private static readonly IBrush CardEdge = Brush(150, 70, 96, 116);
    private static readonly IBrush ListBack = Brush(96, 41, 54, 62);
    private static bool open;

    private readonly TextBlock title = Text("", TitleSize);
    private readonly StackPanel info = new() { Spacing = 8, Margin = new Thickness(12, 8) };
    private readonly ComboBox drills = new()
    {
        Width = 190, Height = ControlHeight, MinHeight = 0, FontSize = TextSize,
        VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(10, 0, 0, 0),
        VerticalContentAlignment = VerticalAlignment.Center,
        ItemTemplate = new FuncDataTemplate<DrillSetting>((setting, _) => new TextBlock
            { Text = UiTexts.Current.DrillsChoice(setting), FontSize = TextSize }),
    };
    private readonly CheckBox usePlugin = new() { FontSize = TextSize, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider spacing = new()
    {
        Minimum = LineSettings.SpacingLow, Maximum = LineSettings.SpacingHigh, TickFrequency = 1,
        IsSnapToTickEnabled = true, Width = SliderWidth, VerticalAlignment = VerticalAlignment.Center,
        Value = LineSettings.DefaultSpacing,
    };
    private readonly TextBlock spacingValue = Text("", TextSize);
    private readonly TextBlock locked = Text(UiTexts.Current.SetupLocked, TextSize, Warn);
    private readonly Button apply = NewButton(UiTexts.Current.ApplyButton, 90);
    private readonly Button cancel = NewButton(UiTexts.Current.CancelButton, 90);

    private string key;
    private string shownInfo;
    private MinerSetup saved = MinerSetup.Default;
    private bool filled, filling, flying;

    /// <summary>May be called from any thread.</summary>
    public static void Open(string minerKey) => Dispatcher.UIThread.Post(() =>
    {
        if (open) return;
        try
        {
            SharedUIComponent sharedUi = GameAccess.GetSharedUI();
            if (sharedUi == null)
            {
                FlightLog.Warn("Miner dialog: shared UI not available.");
                return;
            }
            sharedUi.CreateScreen<MinerSetupScreen>(new MinerScreenViewModel { Key = minerKey }, showCursor: true);
            open = true;
        }
        catch (Exception e)
        {
            FlightLog.Error("Miner dialog could not be opened: " + e);
        }
    });

    public MinerSetupScreen()
    {
        Build();
        // Tunnel: the dropdown and the slider would otherwise take the key; an open dropdown closes first.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Escape || drills.IsDropDownOpen) return;
            e.Handled = true;
            Dispose();
            MinerScreen.CloseOpen(); // one Esc closes the list under it too
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is not MinerScreenViewModel model) return;
        open = true;
        key = model.Key;
        model.Refresh = Refresh;
        model.Closed = () => open = false;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        open = false;
    }

    private void Build()
    {
        UiTexts texts = UiTexts.Current;
        foreach (DrillSetting setting in Enum.GetValues<DrillSetting>()) drills.Items.Add(setting);
        usePlugin.Content = texts.SetupUsePlugin(Config.Current.LineSpacingPercent);
        drills.SelectionChanged += (_, _) => Changed();
        usePlugin.IsCheckedChanged += (_, _) => Changed();
        spacing.ValueChanged += (_, _) => Changed();
        apply.Click += (_, _) => Apply();
        cancel.Click += (_, _) => Dispose();
        title.HorizontalAlignment = HorizontalAlignment.Center;
        locked.IsVisible = false;

        ScrollViewer infoScroll = new()
        {
            Content = info,
            MaxHeight = InfoMaxHeight,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Border infoBox = new() { Background = ListBack, Child = infoScroll };

        StackPanel settings = new() { Spacing = 10 };
        TextBlock head = Text(texts.MinerSetupTitle, HeadSize, Head);
        head.FontWeight = FontWeight.Bold;
        settings.Children.Add(head);
        settings.Children.Add(drills);
        settings.Children.Add(Text(texts.SettingsSpacing, TextSize, Dim));
        settings.Children.Add(usePlugin);
        StackPanel sliderRow = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        sliderRow.Children.Add(spacing);
        sliderRow.Children.Add(spacingValue);
        settings.Children.Add(sliderRow);
        settings.Children.Add(locked);
        Border settingsBox = new()
        {
            Child = settings, Padding = new Thickness(12, 10), CornerRadius = new CornerRadius(6),
            Background = CardBack, BorderBrush = CardEdge, BorderThickness = new Thickness(1),
        };

        StackPanel footer = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(apply);
        footer.Children.Add(cancel);

        StackPanel layout = new() { Margin = new Thickness(16), Spacing = 12 };
        layout.Children.Add(title);
        layout.Children.Add(infoBox);
        layout.Children.Add(settingsBox);
        layout.Children.Add(footer);

        Border border = new()
        {
            Background = new SolidColorBrush(Color.FromArgb(230, 37, 47, 53)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(160, 66, 77, 99)),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = layout,
        };
        Grid root = new() { Background = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)) };
        root.Children.Add(border);

        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Background = Brushes.Transparent;
        Content = root;
        ShowSpacing();
    }

    /// <summary>What the controls say now.</summary>
    private MinerSetup Chosen() => new(drills.SelectedItem is DrillSetting d ? d : DrillSetting.Front,
        usePlugin.IsChecked == true ? null : (int)Math.Round(spacing.Value));

    private void Changed()
    {
        if (filling) return;
        ShowSpacing();
        ShowButtons();
    }

    /// <summary>The slider shows the plugin's spacing, dimmed, while the miner follows it.</summary>
    private void ShowSpacing()
    {
        bool plugin = usePlugin.IsChecked == true;
        bool canEdit = !flying && !plugin;
        spacing.IsHitTestVisible = spacing.Focusable = canEdit;
        spacing.Opacity = canEdit ? 1 : LockedOpacity;
        if (plugin)
        {
            filling = true;
            spacing.Value = Config.Current.LineSpacingPercent;
            filling = false;
        }
        spacingValue.Text = UiTexts.Current.Percent(spacing.Value);
    }

    private void ShowButtons()
    {
        bool enabled = filled && !flying && Chosen() != saved;
        if (apply.IsEnabled != enabled) apply.IsEnabled = enabled;
    }

    private void Apply()
    {
        if (key == null || flying) return;
        FlightControl.RequestSetup(key, Chosen());
        Dispose();
    }

    private void Refresh()
    {
        try
        {
            MinerRow row = FlightControl.Rows?.FirstOrDefault(r => r.Key == key);
            if (row == null) return;
            string name = row.Name.Contains(row.Tag, StringComparison.OrdinalIgnoreCase) ? row.Name : $"{row.Tag} {row.Name}";
            if (title.Text != name) title.Text = name;
            saved = row.Setup;
            if (!filled)
            {
                filling = true; // the first values are not the player's pick
                drills.SelectedItem = saved.Drills;
                usePlugin.IsChecked = saved.SpacingPercent == null;
                spacing.Value = saved.SpacingPercent ?? Config.Current.LineSpacingPercent;
                filling = false;
                filled = true;
            }
            bool nowFlying = row.CanStop;
            if (nowFlying != flying || !filled)
            {
                flying = nowFlying;
                Lock(drills, flying);
                Lock(usePlugin, flying);
                locked.IsVisible = flying;
            }
            if (flying && drills.IsDropDownOpen) drills.IsDropDownOpen = false;
            ShowSpacing();
            ShowButtons();
            ShowInfo(row.Info);
        }
        catch (Exception e)
        {
            FlightLog.Error("Miner dialog refresh failed: " + e);
        }
    }

    /// <summary>Dimmed, not disabled: the game's disabled style paints the chosen text almost invisible.</summary>
    private static void Lock(Control control, bool on)
    {
        control.IsHitTestVisible = control.Focusable = !on;
        control.Opacity = on ? LockedOpacity : 1;
    }

    private void ShowInfo(MinerSheet sheet)
    {
        string text = sheet?.AllText();
        if (text == shownInfo) return;
        shownInfo = text;
        info.Children.Clear();
        if (sheet != null) MinerTip.Fill(info, sheet);
    }

    private static IBrush Brush(byte alpha, byte red, byte green, byte blue) =>
        new ImmutableSolidColorBrush(Color.FromArgb(alpha, red, green, blue));

    private static TextBlock Text(string text, double size, IBrush brush = null) => new()
    {
        Text = text, FontSize = size, Foreground = brush ?? Brushes.White,
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
    };

    private static Button NewButton(string text, double minWidth) => new()
    {
        Content = text, FontSize = TextSize, MinWidth = minWidth, Height = ControlHeight, MinHeight = 0,
        Padding = new Thickness(10, 2), HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };
}
