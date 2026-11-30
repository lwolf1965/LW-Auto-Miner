// From CometWorks/client2-plugin-template (MIT, (c) 2026 Viktor Ferenczi). LW Auto Miner: real types, keyboard only,
// plain-text key names.
using System.Collections.Generic;
using System.Xml.Serialization;
using Keen.VRage.Core.Input;
using Keen.VRage.Input;

namespace ClientPlugin.Settings;

/// <summary>A key with modifiers, saved as Windows virtual-key codes.</summary>
public struct Binding
{
    /// <summary>The main key; 0 when nothing is set.</summary>
    public int Vk;
    public bool Ctrl;
    public bool Alt;
    public bool Shift;

    public Binding(int vk, bool ctrl = false, bool alt = false, bool shift = false)
    {
        Vk = vk;
        Ctrl = ctrl;
        Alt = alt;
        Shift = shift;
    }

    [XmlIgnore]
    public readonly bool IsBound => Vk != 0;

    [XmlIgnore]
    public readonly string Name => KeyNames.Describe(Vk, Ctrl, Alt, Shift);

    internal readonly DigitalInput MainInput => new(Vk, GenericDeviceClass.Keyboard);

    /// <summary>The main key is down, with every modifier of the binding. Other modifiers do not matter.</summary>
    internal readonly bool IsDown(IInputDevice keyboard) =>
        keyboard.GetDigitalState(MainInput) &&
        (!Ctrl || keyboard.GetDigitalState(KeyboardInputs.Control)) &&
        (!Alt || keyboard.GetDigitalState(KeyboardInputs.Alt)) &&
        (!Shift || keyboard.GetDigitalState(KeyboardInputs.Shift));

    /// <summary>The game's form of the binding, for its key dialog. Null when the game cannot make it.</summary>
    internal readonly InputControl ToInputControl(InputActionDefinition action)
    {
        if (!IsBound) return null;
        List<InputId> modifiers = new();
        if (Ctrl) modifiers.Add(KeyboardInputs.Control);
        if (Alt) modifiers.Add(KeyboardInputs.Alt);
        if (Shift) modifiers.Add(KeyboardInputs.Shift);
        InputControlComposer.KeyboardDefault.TryCompose(action, MainInput, modifiers, out InputControl control);
        return control;
    }

    /// <summary>Nothing is set when there is no keyboard key besides the modifiers.</summary>
    internal static Binding FromInputControl(InputControl control)
    {
        Binding binding = new();
        if (control == null) return binding;
        foreach (InputId input in control.Inputs)
        {
            if (input == KeyboardInputs.Control) binding.Ctrl = true;
            else if (input == KeyboardInputs.Alt) binding.Alt = true;
            else if (input == KeyboardInputs.Shift) binding.Shift = true;
            else if (input.DeviceClass == ((InputId)KeyboardInputs.Control).DeviceClass) binding.Vk = input.Index;
        }
        return binding;
    }
}
