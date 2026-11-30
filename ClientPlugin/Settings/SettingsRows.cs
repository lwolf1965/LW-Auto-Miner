// The rows of CometWorks/client2-plugin-template (MIT, (c) 2026 Viktor Ferenczi). LW Auto Miner: typed rows, not
// rows made from attributes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ClientPlugin.Flight;
using ClientPlugin.Tools;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.InputCompositionDialog;
using Keen.VRage.Core.Input;
using Keen.VRage.Input;
using Keen.VRage.Library.Localization;
using Keen.VRage.UI.Shared.ViewModels;
using Button = Avalonia.Controls.Button;

namespace ClientPlugin.Settings;

/// <summary>One settings row: the label on the left, the control on the right.</summary>
internal static class SettingsRows
{
    private const double LabelWidth = 320, LabelSize = 20, RowHeight = 52;
    private const double SliderWidth = 240, KeyButtonWidth = 220;

    public static Control SliderRow(string label, int low, int high, int value, Action<int> changed)
    {
        Slider slider = new()
        {
            Minimum = low,
            Maximum = high,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Width = SliderWidth,
            VerticalAlignment = VerticalAlignment.Center,
            Value = value
        };
        slider.ValueChanged += (_, _) =>
        {
            changed((int)Math.Round(slider.Value));
            ShowWhole(slider);
        };
        slider.Loaded += (_, _) => ShowWhole(slider);
        return Row(label, slider);
    }

    /// <summary>A button with the key; a click opens the game's key dialog. A right click clears the key.</summary>
    public static Control KeyRow(string label, Func<Binding> read, Action<Binding> changed)
    {
        Button button = new()
        {
            Content = read().Name,
            Padding = new Thickness(12, 4, 12, 4),
            MinWidth = KeyButtonWidth,
            Height = RowHeight
        };
        void Set(Binding binding)
        {
            changed(binding);
            button.Content = read().Name;
        }
        button.Click += (_, _) => AskForKey(label, read(), Set);
        button.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Right) return;
            Set(new Binding());
            e.Handled = true;
        };
        return Row(label, button);
    }

    private static void AskForKey(string label, Binding now, Action<Binding> chosen)
    {
        SharedUIComponent sharedUi = GameAccess.GetSharedUI();
        IViewModelFactory factory = GameAccess.GetViewModelFactory();
        if (sharedUi == null || factory == null)
        {
            FlightLog.Warn("SETTINGS the key dialog is not available");
            return;
        }
        // Only for the dialog: it checks the input type with it and shows it.
        InputActionDefinition action = new(LocKey.FromString(label), InputType.Digital);
        sharedUi.ShowDialog(new InputCompositionDialogViewModel(
            currentBinding: now.ToInputControl(action),
            action: action,
            onBindingConfirmed: control => chosen(Binding.FromInputControl(control)),
            onCancelled: () => { },
            factory: factory));
    }

    private static Grid Row(string labelText, Control value)
    {
        Grid grid = new() { Margin = new Thickness(0, 2, 0, 4), MinHeight = RowHeight };
        grid.ColumnDefinitions.Add(new ColumnDefinition(LabelWidth, GridUnitType.Pixel));
        grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));

        TextBlock label = new()
        {
            Text = labelText,
            Foreground = Brushes.White,
            FontSize = LabelSize,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        grid.Children.Add(label);

        StackPanel holder = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        holder.Children.Add(value);
        Grid.SetColumn(holder, 1);
        grid.Children.Add(holder);
        return grid;
    }

    /// <summary>
    /// The game's slider shows its value with two decimals ("30.00"); its number text is given the whole number (from
    /// LW Build Planner). With another template the game's text stays.
    /// </summary>
    private static void ShowWhole(Slider slider)
    {
        try
        {
            string whole = ((int)Math.Round(slider.Value)).ToString(CultureInfo.CurrentCulture);
            List<TextBlock> numbers = slider.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => double.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ||
                            double.TryParse(t.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out _))
                .ToList();
            foreach (TextBlock text in numbers) text.Text = whole;
        }
        catch (Exception)
        {
            // only the look
        }
    }
}
