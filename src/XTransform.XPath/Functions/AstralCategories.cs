// Helpers for supplementary-plane code points (U+10000–U+10FFFF): range arithmetic and surrogate-pair regex fragments.
// .NET regexes work on UTF-16 code units, so \p{..} never matches a surrogate pair; the
// translator uses these ranges to add explicit surrogate-pair alternatives (F&O §7.6.1 defines
// the regex dialect over code points).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace XTransform.XPath.Functions;

/// <summary>A closed range of code points.</summary>
internal readonly struct CodePointRange
{
    public CodePointRange(int first, int last)
    {
        First = first;
        Last = last;
    }

    public int First { get; }

    public int Last { get; }
}

internal static class AstralCategories
{
    /// <summary>
    /// Renders <paramref name="ranges"/> as a .NET regex fragment (alternation of surrogate-pair
    /// patterns), or null when the set is empty.
    /// </summary>
    public static string? ToPattern(IReadOnlyList<CodePointRange> ranges)
    {
        // high surrogate -> low-surrogate ranges
        SortedDictionary<int, StringBuilder> byHigh = new SortedDictionary<int, StringBuilder>();
        foreach (CodePointRange r in ranges)
        {
            int first = r.First;
            int last = r.Last;
            while (first <= last)
            {
                int high = 0xD800 + ((first - 0x10000) >> 10);
                int blockEnd = (((first - 0x10000) | 0x3FF) + 0x10000);
                int segLast = Math.Min(last, blockEnd);
                int lowFirst = 0xDC00 + ((first - 0x10000) & 0x3FF);
                int lowLast = 0xDC00 + ((segLast - 0x10000) & 0x3FF);

                if (!byHigh.TryGetValue(high, out StringBuilder? lows))
                {
                    lows = new StringBuilder();
                    byHigh[high] = lows;
                }

                AppendRange(lows, lowFirst, lowLast);
                first = segLast + 1;
            }
        }

        if (byHigh.Count == 0)
        {
            return null;
        }

        // Merge consecutive high surrogates that share the same low-surrogate class.
        StringBuilder sb = new StringBuilder();
        int groupStart = -1;
        int groupEnd = -1;
        string? groupLows = null;
        foreach (KeyValuePair<int, StringBuilder> kv in byHigh)
        {
            string lows = kv.Value.ToString();
            if (groupLows is not null && kv.Key == groupEnd + 1 && string.Equals(lows, groupLows, StringComparison.Ordinal))
            {
                groupEnd = kv.Key;
                continue;
            }

            if (groupLows is not null)
            {
                AppendGroup(sb, groupStart, groupEnd, groupLows);
            }

            groupStart = kv.Key;
            groupEnd = kv.Key;
            groupLows = lows;
        }

        AppendGroup(sb, groupStart, groupEnd, groupLows!);
        return sb.ToString();
    }

    /// <summary>The union of several range lists, normalised (sorted, merged).</summary>
    public static List<CodePointRange> Union(IEnumerable<CodePointRange> ranges)
    {
        List<CodePointRange> sorted = new List<CodePointRange>(ranges);
        sorted.Sort((a, b) => a.First.CompareTo(b.First));
        List<CodePointRange> merged = new List<CodePointRange>();
        foreach (CodePointRange r in sorted)
        {
            if (merged.Count > 0 && r.First <= merged[merged.Count - 1].Last + 1)
            {
                CodePointRange prev = merged[merged.Count - 1];
                merged[merged.Count - 1] = new CodePointRange(prev.First, Math.Max(prev.Last, r.Last));
            }
            else
            {
                merged.Add(r);
            }
        }

        return merged;
    }

    private static void AppendGroup(StringBuilder sb, int highFirst, int highLast, string lows)
    {
        if (sb.Length > 0)
        {
            sb.Append('|');
        }

        sb.Append(highFirst == highLast ? Escape(highFirst) : "[" + Escape(highFirst) + "-" + Escape(highLast) + "]");
        sb.Append('[').Append(lows).Append(']');
    }

    private static void AppendRange(StringBuilder sb, int first, int last)
    {
        sb.Append(Escape(first));
        if (last > first)
        {
            sb.Append('-').Append(Escape(last));
        }
    }

    private static string Escape(int unit) => "\\u" + unit.ToString("X4", CultureInfo.InvariantCulture);
}
