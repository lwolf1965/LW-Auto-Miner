using System;
using System.Text;

namespace ClientPlugin.Record;

/// <summary>Run-length text of map cells: "count:code" separated by spaces.</summary>
internal static class RunLength
{
    public static string Encode(ReadOnlySpan<int> codes)
    {
        StringBuilder text = new();
        for (int start = 0; start < codes.Length;)
        {
            int end = start + 1;
            while (end < codes.Length && codes[end] == codes[start]) end++;
            if (start > 0) text.Append(' ');
            text.Append(end - start).Append(':').Append(codes[start]);
            start = end;
        }
        return text.ToString();
    }
}
