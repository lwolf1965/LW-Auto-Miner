using System;
using System.Text;

namespace ClientPlugin.Record;

/// <summary>Run-length text of map cells: "count:code" separated by spaces.</summary>
internal static class RunLength
{
    public static string Encode(ReadOnlySpan<int> codes)
    {
        var text = new StringBuilder();
        for (var start = 0; start < codes.Length;)
        {
            var end = start + 1;
            while (end < codes.Length && codes[end] == codes[start]) end++;
            if (start > 0) text.Append(' ');
            text.Append(end - start).Append(':').Append(codes[start]);
            start = end;
        }
        return text.ToString();
    }
}
