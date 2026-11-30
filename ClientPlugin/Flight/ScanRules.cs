using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClientPlugin.Flight;

internal static class ScanRules
{
    /// <summary><paramref name="count"/> places from -1 to 1, both ends included. One place is the middle.</summary>
    public static IReadOnlyList<float> Places(int count) =>
        count < 2 ? new[] { 0f } : Enumerable.Range(0, count).Select(i => -1f + 2f * i / (count - 1)).ToArray();

    /// <summary>How many places cover this width with at most <paramref name="spacing"/> between them.</summary>
    public static int CountFor(double width, double spacing) => (int)Math.Ceiling(width / spacing - 1e-6) + 1;

    /// <summary>One row, each value 6 wide; "." where a ray hit no rock.</summary>
    public static string Row(IEnumerable<double?> metres) => string.Concat(metres.Select(m =>
        (m is { } value ? value.ToString("0.00", CultureInfo.InvariantCulture) : ".").PadLeft(6)));
}
