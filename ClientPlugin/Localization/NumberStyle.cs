using System;
using System.Globalization;
using System.Text;

namespace ClientPlugin.Localization;

/// <summary>How a language writes numbers: the decimal mark and the thousands separator. Digits stay 0-9 everywhere.</summary>
internal sealed class NumberStyle
{
    /// <summary>1 677.5, the English texts.</summary>
    public static readonly NumberStyle English = new(".", " ");

    /// <summary>1 677,5: Russian, Czech, Polish, French, Spanish.</summary>
    public static readonly NumberStyle Spaced = new(",", " ");

    /// <summary>1.677,5: German, Italian, Portuguese, Turkish.</summary>
    public static readonly NumberStyle European = new(",", ".");

    /// <summary>1,677.5: Japanese, Korean, Chinese.</summary>
    public static readonly NumberStyle CommaGrouped = new(".", ",");

    private readonly string decimalMark;
    private readonly string thousands;

    private NumberStyle(string decimalMark, string thousands)
    {
        this.decimalMark = decimalMark;
        this.thousands = thousands;
    }

    /// <summary>The value rounded to <paramref name="decimals"/> places, with thousands separators.</summary>
    public string Group(double value, int decimals) =>
        Swap(Math.Round(value, decimals, MidpointRounding.AwayFromZero)
            .ToString("N" + decimals, CultureInfo.InvariantCulture));

    /// <summary>The value in a .NET custom format such as "0.00", with this language's decimal mark.</summary>
    public string Fixed(double value, string format) => Swap(value.ToString(format, CultureInfo.InvariantCulture));

    /// <summary>Two significant digits: 3.2, 17, 3 900.</summary>
    public string TwoDigits(double value)
    {
        if (value <= 0) return "0";
        double step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
        double rounded = Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
        return rounded >= 10 ? Group(rounded, 0) : Fixed(rounded, "0.##");
    }

    /// <summary>Invariant text in, this language's marks out.</summary>
    private string Swap(string invariant)
    {
        StringBuilder text = new(invariant.Length + 4);
        foreach (char c in invariant)
        {
            if (c == ',') text.Append(thousands);
            else if (c == '.') text.Append(decimalMark);
            else text.Append(c);
        }
        return text.ToString();
    }
}
