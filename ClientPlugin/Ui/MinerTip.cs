using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClientPlugin.Flight;
using ClientPlugin.Localization;

namespace ClientPlugin.Ui;

/// <summary>
/// The tooltip on a miner's name, shown while the mouse is over it: problems on top, then mass and thrust on the left
/// and the rest on the right. Colours as in the miner window.
/// </summary>
internal sealed class MinerTip
{
    /// <summary>The smallest text that still reads well at 1080p; the game scales its interface.</summary>
    private const double TextSize = 12;
    private const double ColumnGap = 22, CellGap = 10, SectionGap = 8, TitleGap = 2;
    /// <summary>Solid (Lone): in game even 5% see-through let the dialog be read through it.</summary>
    private const byte BackAlpha = 255;
    private const double ProblemsMaxWidth = 520, ValueMaxWidth = 260;
    private const int ShowDelayMilliseconds = 300;

    private static readonly IBrush Head = Brush(255, 140, 200, 220);
    private static readonly IBrush Dim = Brush(255, 160, 170, 175);
    private static readonly IBrush Bad = Brush(255, 255, 110, 100);
    private static readonly IBrush Allowed = Brush(255, 255, 200, 90);
    private static readonly IBrush Back = Brush(BackAlpha, 28, 37, 43);
    private static readonly IBrush Edge = Brush(200, 70, 96, 116);

    private readonly StackPanel body = new() { Spacing = SectionGap };
    private readonly ToolTip tip;
    private string shown;
    private static bool logged;

    /// <summary>Where the popup's sizes are logged.</summary>
    public static Action<string> Log { get; set; }

    public MinerTip()
    {
        // A ToolTip of our own, with its own frame: the game's tooltip style cut a wide one off and let more show
        // through. The values set here win over a style.
        tip = new ToolTip
        {
            Content = body,
            Opacity = 1,
            MaxWidth = double.PositiveInfinity,
            Template = new FuncControlTemplate<ToolTip>((owner, scope) => new Border
            {
                Background = Back,
                BorderBrush = Edge,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8),
                Child = new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    [!ContentPresenter.ContentProperty] = owner[!ContentControl.ContentProperty],
                }.RegisterInNameScope(scope),
            }),
        };
        tip.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(FreeThePopup, DispatcherPriority.Background);
    }

    /// <summary>
    /// The popup around the tooltip may be limited by the game's style too: no width limit and nothing see-through up
    /// to the popup itself. The first time, what was there is logged.
    /// </summary>
    private void FreeThePopup()
    {
        try
        {
            List<string> found = new();
            foreach (Visual visual in tip.GetSelfAndVisualAncestors())
            {
                if (visual is not Layoutable part) continue;
                found.Add(FormattableString.Invariant(
                    $"{part.GetType().Name} opacity={part.Opacity:0.##} maxWidth={part.MaxWidth:0} width={part.Bounds.Width:0} wanted={part.DesiredSize.Width:0}"));
                if (visual is OverlayLayer or TopLevel) break;
                part.Opacity = 1;
                part.MaxWidth = double.PositiveInfinity;
                if (visual is OverlayPopupHost) break;
            }
            if (logged) return;
            logged = true;
            Log?.Invoke($"TOOLTIP popup, content wants {body.DesiredSize.Width:0}: {string.Join(" | ", found)}");
        }
        catch (Exception e)
        {
            Log?.Invoke("TOOLTIP popup could not be set: " + e);
        }
    }

    /// <summary>Gives <paramref name="target"/> this tooltip while there is something to show.</summary>
    public void Show(Control target, MinerSheet sheet)
    {
        if (sheet == null)
        {
            if (shown != null) ToolTip.SetTip(target, null);
            shown = null;
            return;
        }
        string text = sheet.AllText();
        if (text == shown) return;
        bool first = shown == null;
        shown = text;
        // Also while it is open: the values change in place.
        Fill(body, sheet);
        if (!first) return;
        ToolTip.SetTip(target, tip);
        ToolTip.SetPlacement(target, PlacementMode.Right);
        ToolTip.SetShowDelay(target, ShowDelayMilliseconds);
    }

    /// <summary>The sheet in <paramref name="body"/>; the miner's own dialog shows it too.</summary>
    internal static void Fill(StackPanel body, MinerSheet sheet)
    {
        body.Children.Clear();
        if (sheet.Problems != null)
        {
            StackPanel problems = new();
            problems.Children.Add(Title(sheet.ProblemsTitle, Bad));
            TextBlock list = Text(sheet.Problems, Bad);
            list.MaxWidth = ProblemsMaxWidth;
            list.TextWrapping = TextWrapping.Wrap;
            problems.Children.Add(list);
            body.Children.Add(problems);
        }

        StackPanel left = new() { Spacing = SectionGap };
        left.Children.Add(Sections(new[] { sheet.Mass }));
        if (sheet.Thrust != null) left.Children.Add(Thrust(sheet.Thrust));
        Control right = Sections(sheet.Right);

        StackPanel columns = new() { Orientation = Orientation.Horizontal, Spacing = ColumnGap };
        columns.Children.Add(left);
        columns.Children.Add(right);
        body.Children.Add(columns);
    }

    /// <summary>
    /// Sections below each other in one grid, so all of them share the label column. Not with a shared size group: that
    /// widens the labels in a second layout pass, and the game's popup keeps the width of the first one, which cut off
    /// the longest values.
    /// </summary>
    private static Control Sections(IEnumerable<SheetSection> sections)
    {
        Grid grid = NewGrid(2);
        int row = 0;
        foreach (SheetSection section in sections)
        {
            TextBlock title = Title(section.Title, Head);
            title.Margin = new Thickness(0, row == 0 ? 0 : SectionGap, 0, TitleGap);
            Put(grid, title, row++, 0);
            Grid.SetColumnSpan(title, 2);
            foreach (SheetLine line in section.Lines)
            {
                TextBlock value = Text(line.Value, line.Bad ? Bad : Brushes.White);
                value.MaxWidth = ValueMaxWidth;
                value.TextWrapping = TextWrapping.Wrap;
                Put(grid, Text(line.Label, line.Bad ? Bad : Dim), row, 0);
                Put(grid, value, row++, 1);
            }
        }
        return grid;
    }

    private static Control Thrust(ThrustSheet thrust)
    {
        bool tonnes = thrust.MaxHeading != null;
        Grid grid = NewGrid(4);
        Put(grid, Text(thrust.ThrustHeading, Head), 0, 1, right: true);
        if (tonnes) Put(grid, Text(thrust.MaxHeading, Head), 0, 2, right: true);
        for (int i = 0; i < thrust.Lines.Count; i++)
        {
            ThrustLine line = thrust.Lines[i];
            int row = i + 1;
            // A weak direction the ship may be without: the whole row in yellow.
            IBrush plain = line.Allowed ? Allowed : Brushes.White;
            Put(grid, Text(line.Direction, line.Allowed ? Allowed : Dim), row, 0);
            Put(grid, Text(line.Thrust, plain), row, 1, right: true);
            if (tonnes) Put(grid, Text(line.Max, line.MaxBad ? Bad : plain), row, 2, right: true);
            if (line.Weakest) Put(grid, Text(UiTexts.Current.InfoWeakest, Dim), row, 3);
        }
        StackPanel panel = new();
        panel.Children.Add(Titled(thrust.Title, grid));
        if (tonnes) panel.Children.Add(Text(thrust.Note, Dim));
        return panel;
    }

    private static Control Titled(string title, Control content)
    {
        StackPanel panel = new() { Spacing = TitleGap };
        panel.Children.Add(Title(title, Head));
        panel.Children.Add(content);
        return panel;
    }

    private static Grid NewGrid(int columns)
    {
        Grid grid = new();
        for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        return grid;
    }

    private static void Put(Grid grid, Control control, int row, int column, bool right = false)
    {
        while (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        if (right) control.HorizontalAlignment = HorizontalAlignment.Right;
        if (column > 0) control.Margin = new Thickness(CellGap, 0, 0, 0);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static TextBlock Title(string text, IBrush brush)
    {
        TextBlock title = Text(text, brush);
        title.FontWeight = FontWeight.Bold;
        return title;
    }

    private static TextBlock Text(string text, IBrush brush) =>
        new() { Text = text, FontSize = TextSize, Foreground = brush };

    private static IBrush Brush(byte alpha, byte red, byte green, byte blue) =>
        new ImmutableSolidColorBrush(Color.FromArgb(alpha, red, green, blue));
}
