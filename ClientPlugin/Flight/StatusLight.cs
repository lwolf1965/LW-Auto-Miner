namespace ClientPlugin.Flight;

/// <summary>Colour in sRGB, as a colour picker shows it.</summary>
internal sealed record StatusLight(string Name, bool On, byte Red = 0, byte Green = 0, byte Blue = 0);

/// <summary>How the dialog colours a miner's name and status. Problem: not ready, or the flight was aborted.</summary>
internal enum StatusTone { Normal, Working, Waiting, Problem }

/// <summary>A colour belongs to a state and changes only with it: collect green, done off, failed red.</summary>
internal static class StatusLights
{
    public static readonly StatusLight Travel = new("white", true, 255, 255, 255);
    public static readonly StatusLight Approach = new("blue", true, 0, 0, 255);
    public static readonly StatusLight Remove = new("purple", true, 120, 0, 255);
    public static readonly StatusLight Collect = new("green", true, 0, 255, 0);
    public static readonly StatusLight Circle = new("cyan", true, 0, 255, 255);
    public static readonly StatusLight BackOff = new("magenta", true, 255, 0, 255);
    public static readonly StatusLight Return = new("orange", true, 255, 100, 0);
    public static readonly StatusLight Waiting = new("yellow", true, 255, 200, 0);
    public static readonly StatusLight Failed = new("red", true, 255, 0, 0);
    public static readonly StatusLight Pilot = new("white, pilot in control", true, 255, 255, 255);
    public static readonly StatusLight Off = new("off", false);

    /// <summary>
    /// The dialog's tone for the look of a flight state or of a flight's end. A state without a light is at work too.
    /// </summary>
    public static StatusTone ToneOf(StatusLight look) =>
        look == Waiting ? StatusTone.Waiting
        : look == Failed ? StatusTone.Problem
        : look == Off ? StatusTone.Normal
        : StatusTone.Working;

    /// <summary>The look at the end: every aborted flight is failed, also one the player stopped.</summary>
    public static StatusLight ForEnd(StopReason reason) => reason == StopReason.None ? Off : Failed;
}
