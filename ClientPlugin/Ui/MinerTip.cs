using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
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
    private const double ColumnGap = 22, CellGap = 10, SectionGap = 8;
    private const double ProblemsMaxWidth = 520, ValueMaxWidth = 220;
    private const int ShowDelayMilliseconds = 300;

    private static readonly IBrush Head = Brush(255, 140, 200, 220);
    private static readonly IBrush Dim = Brush(255, 160, 170, 175);
    private static readonly IBrush Bad = Brush(255, 255, 110, 100);
    private static readonly IBrush Back = Brush(250, 28, 37, 43);
    private static readonly IBrush Edge = Brush(200, 70, 96, 116);

    private readonly StackPanel body = new() { Spacing = SectionGap };
    private readonly ToolTip tip;
    private string shown;

    public MinerTip()
    {
        // A ToolTip of our own: the theme's would cut a wide one off.
        tip = new ToolTip
        {
            Content = body,
            MaxWidth = 900,
            Background = Back,
            BorderBrush = Edge,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8),
        };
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
        Fill(sheet);
        if (!first) return;
        ToolTip.SetTip(target, tip);
        ToolTip.SetPlacement(target, PlacementMode.Right);
        ToolTip.SetShowDelay(target, ShowDelayMilliseconds);
    }

    private void Fill(MinerSheet sheet)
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
        left.Children.Add(Section(sheet.Mass));
        if (sheet.Thrust != null) left.Children.Add(Thrust(sheet.Thrust));
        StackPanel right = new() { Spacing = SectionGap };
        Grid.SetIsSharedSizeScope(right, true); // one label column for all its sections
        right.Children.AddRange(sheet.Right.Select(Section));

        StackPanel columns = new() { Orientation = Orientation.Horizontal, Spacing = ColumnGap };
        columns.Children.Add(left);
        columns.Children.Add(right);
        body.Children.Add(columns);
    }

    private static Control Section(SheetSection section)
    {
        Grid grid = NewGrid(2);
        grid.ColumnDefinitions[0].SharedSizeGroup = "Label";
        for (int row = 0; row < section.Lines.Count; row++)
        {
            SheetLine line = section.Lines[row];
            TextBlock value = Text(line.Value, line.Bad ? Bad : Brushes.White);
            value.MaxWidth = ValueMaxWidth;
            value.TextWrapping = TextWrapping.Wrap;
            Put(grid, Text(line.Label, line.Bad ? Bad : Dim), row, 0);
            Put(grid, value, row, 1);
        }
        return Titled(section.Title, grid);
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
            Put(grid, Text(line.Direction, Dim), row, 0);
            Put(grid, Text(line.Thrust, Brushes.White), row, 1, right: true);
            if (tonnes) Put(grid, Text(line.Max, line.MaxBad ? Bad : Brushes.White), row, 2, right: true);
            if (line.Weakest) Put(grid, Text(UiTexts.Current.InfoWeakest, Dim), row, 3);
        }
        StackPanel panel = new();
        panel.Children.Add(Titled(thrust.Title, grid));
        if (tonnes) panel.Children.Add(Text(thrust.Note, Dim));
        return panel;
    }

    private static Control Titled(string title, Control content)
    {
        StackPanel panel = new() { Spacing = 2 };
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
