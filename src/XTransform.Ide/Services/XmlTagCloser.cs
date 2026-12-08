using System;

namespace XTransform.Ide.Services;

/// <summary>Works out the end tag to insert when the user types the <c>&gt;</c> of a start tag.</summary>
internal static class XmlTagCloser
{
    /// <summary>
    /// Looks at the text before a just-typed <c>&gt;</c> and returns the matching end tag when that <c>&gt;</c> finished a start tag.
    /// </summary>
    /// <param name="textBeforeGreaterThan">All the text up to, but not including, the <c>&gt;</c>.</param>
    /// <returns>For <c>&lt;item id="1"</c> the string <c>&lt;/item&gt;</c>; <see langword="null"/> after an end tag, an empty-element tag, a comment, a processing instruction or a declaration.</returns>
    public static string? GetClosingTag(string textBeforeGreaterThan)
    {
        int open = textBeforeGreaterThan.LastIndexOf('<');
        if (open < 0 || open + 1 >= textBeforeGreaterThan.Length)
        {
            return null;
        }

        // A '>' inside an attribute value or a later '<'..'>' pair means the tag was already closed.
        string tag = textBeforeGreaterThan.Substring(open + 1);
        char first = tag[0];
        if (first == '/' || first == '!' || first == '?' || tag[tag.Length - 1] == '/' || !IsNameStart(first))
        {
            return null;
        }

        int end = 0;
        while (end < tag.Length && IsNameChar(tag[end]))
        {
            end++;
        }

        // A quote that is still open means the '>' belongs to an attribute value.
        if (CountQuotes(tag, '"') % 2 != 0 || CountQuotes(tag, '\'') % 2 != 0)
        {
            return null;
        }

        return string.Concat("</", tag.AsSpan(0, end), ">");
    }

    private static bool IsNameStart(char c) => char.IsLetter(c) || c == '_' || c == ':';

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == ':' || c == '-' || c == '.';

    private static int CountQuotes(string text, char quote)
    {
        int count = 0;
        foreach (char c in text)
        {
            if (c == quote)
            {
                count++;
            }
        }

        return count;
    }
}
