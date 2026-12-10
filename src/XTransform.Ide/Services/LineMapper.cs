using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>
/// Works out where lines of a text went after an edit, so that things attached to lines (breakpoints) can follow it. The edit is found
/// by comparing the two texts: what they share at the start and at the end stays, and what lies between is one replaced region.
/// </summary>
internal static class LineMapper
{
    /// <summary>Maps lines of <paramref name="oldText"/> to the lines of <paramref name="newText"/> they became.</summary>
    /// <param name="oldText">The text before the edit.</param>
    /// <param name="newText">The text after it.</param>
    /// <param name="lines">The 1-based lines of the old text to map.</param>
    /// <returns>
    /// Old line to new line, without the lines the edit removed. A whole-line edit (lines pasted or deleted) removes the old lines that
    /// have no counterpart; any other edit (typing, Enter, joining lines) treats the lines it touches as one block, in which the i-th
    /// line stays the i-th line (so Enter in the middle of a line keeps it on the first half, and joining keeps the first line).
    /// </returns>
    public static Dictionary<int, int> Map(string oldText, string newText, IReadOnlyCollection<int> lines)
    {
        Dictionary<int, int> map = new Dictionary<int, int>(lines.Count);
        if (string.Equals(oldText, newText, System.StringComparison.Ordinal))
        {
            foreach (int line in lines)
            {
                map[line] = line;
            }

            return map;
        }

        int common = System.Math.Min(oldText.Length, newText.Length);
        int p = 0;
        while (p < common && oldText[p] == newText[p])
        {
            p++;
        }

        int s = 0;
        while (s < common - p && oldText[oldText.Length - 1 - s] == newText[newText.Length - 1 - s])
        {
            s++;
        }

        int oldEnd = oldText.Length - s;
        int newEnd = newText.Length - s;
        int removedBreaks = CountBreaks(oldText, p, oldEnd);
        int addedBreaks = CountBreaks(newText, p, newEnd);
        int first = 1 + CountBreaks(oldText, 0, p);
        bool wholeLines = (p == 0 || oldText[p - 1] == '\n')
            && (oldEnd == p || oldText[oldEnd - 1] == '\n')
            && (newEnd == p || newText[newEnd - 1] == '\n');
        int oldBlock = wholeLines ? removedBreaks : removedBreaks + 1;
        int newBlock = wholeLines ? addedBreaks : addedBreaks + 1;
        foreach (int line in lines)
        {
            if (line < first)
            {
                map[line] = line;
            }
            else if (line < first + oldBlock)
            {
                int offset = line - first;
                if (offset < newBlock)
                {
                    map[line] = first + offset;
                }
            }
            else
            {
                map[line] = line + newBlock - oldBlock;
            }
        }

        return map;
    }

    private static int CountBreaks(string text, int start, int end)
    {
        int count = 0;
        for (int i = start; i < end; i++)
        {
            if (text[i] == '\n')
            {
                count++;
            }
        }

        return count;
    }
}
