using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace XTransform.Ide.Services;

/// <summary>A change to a text: replace <see cref="Length"/> characters at <see cref="Offset"/> with <see cref="NewText"/>.</summary>
/// <param name="Offset">Where the change starts.</param>
/// <param name="Length">How many characters are replaced.</param>
/// <param name="NewText">What goes there.</param>
internal readonly record struct TextEdit(int Offset, int Length, string NewText);

/// <summary>
/// Works out small edits to XML text, so a value can be changed without rewriting the document: formatting, comments and everything else
/// stay exactly as they were. Positions come from the line information the tree parser records. Each method returns <see langword="null"/>
/// when the text no longer matches the node (it was edited since it was parsed) or the node is not one it can edit safely.
/// </summary>
internal static class XmlTextEdits
{
    /// <summary>Applies an edit.</summary>
    /// <param name="text">The text.</param>
    /// <param name="edit">The edit.</param>
    /// <returns>The edited text.</returns>
    public static string Apply(string text, TextEdit edit) => text.Remove(edit.Offset, edit.Length).Insert(edit.Offset, edit.NewText);

    /// <summary>Changes the value of an attribute that is in the text.</summary>
    /// <param name="text">The text the attribute was parsed from.</param>
    /// <param name="attribute">The attribute.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? SetAttributeValue(string text, XAttribute attribute, string value)
    {
        IXmlLineInfo info = attribute;
        int start = info.HasLineInfo() ? OffsetOf(text, info.LineNumber, info.LinePosition) : -1;
        if (start < 0 || !NameMatches(ReadName(text, start), attribute.Name.LocalName))
        {
            return null;
        }

        int i = SkipWhitespace(text, start + ReadName(text, start).Length);
        if (i >= text.Length || text[i] != '=')
        {
            return null;
        }

        i = SkipWhitespace(text, i + 1);
        if (i >= text.Length || (text[i] != '"' && text[i] != '\''))
        {
            return null;
        }

        char quote = text[i];
        int end = text.IndexOf(quote, i + 1);
        return end < 0 ? null : new TextEdit(i + 1, end - i - 1, EscapeAttribute(value, quote));
    }

    /// <summary>Adds an attribute without a namespace to an element's start tag.</summary>
    /// <param name="text">The text the element was parsed from.</param>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute's name.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? AddAttribute(string text, XElement element, string name, string value)
    {
        ElementSpan? span = Locate(text, element);
        if (span is not { } s)
        {
            return null;
        }

        // Before the ">" or "/>", after the last attribute: <x a="1" /> becomes <x a="1" b="v" />.
        int at = BackOverWhitespace(text, s.Empty ? s.TagEnd - 1 : s.TagEnd, s.NameStart);
        return new TextEdit(at, 0, " " + name + "=\"" + EscapeAttribute(value, '"') + "\"");
    }

    /// <summary>Replaces the text of an element that holds only text (or nothing).</summary>
    /// <param name="text">The text the element was parsed from.</param>
    /// <param name="element">The element.</param>
    /// <param name="value">The new text.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? SetElementText(string text, XElement element, string value)
    {
        ElementSpan? span = Locate(text, element);
        if (span is not { } s)
        {
            return null;
        }

        if (s.Empty)
        {
            // <x/> becomes <x>value</x>.
            int from = BackOverWhitespace(text, s.TagEnd - 1, s.NameStart);
            string name = ReadName(text, s.NameStart);
            return new TextEdit(from, s.TagEnd + 1 - from, ">" + EscapeText(value) + "</" + name + ">");
        }

        int contentStart = s.TagEnd + 1;
        if (text.IndexOf('<', contentStart, s.EndTagStart - contentStart) >= 0)
        {
            // Comments, processing instructions, CDATA or child elements: not plain text.
            return null;
        }

        return new TextEdit(contentStart, s.EndTagStart - contentStart, EscapeText(value));
    }

    /// <summary>Adds a child element without a namespace at the end of an element's content.</summary>
    /// <param name="text">The text the element was parsed from.</param>
    /// <param name="row">The element that gets the child.</param>
    /// <param name="name">The child's name.</param>
    /// <param name="value">The child's text.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? AddChildElement(string text, XElement row, string name, string value)
    {
        ElementSpan? span = Locate(text, row);
        if (span is not { } s)
        {
            return null;
        }

        string child = "<" + name + ">" + EscapeText(value) + "</" + name + ">";
        if (s.Empty)
        {
            int from = BackOverWhitespace(text, s.TagEnd - 1, s.NameStart);
            return new TextEdit(from, s.TagEnd + 1 - from, ">" + child + "</" + ReadName(text, s.NameStart) + ">");
        }

        if (row.Elements().LastOrDefault() is not { } last)
        {
            // No element children yet: right after the start tag.
            return new TextEdit(s.TagEnd + 1, 0, child);
        }

        IXmlLineInfo lastInfo = last;
        int lastStart = lastInfo.HasLineInfo() ? OffsetOf(text, lastInfo.LineNumber, lastInfo.LinePosition) - 1 : -1;
        if (lastStart < 0 || text[lastStart] != '<')
        {
            return null;
        }

        // After the last child, on a new line with the same indentation when that child starts its own line.
        int at = BackOverWhitespace(text, s.EndTagStart, s.TagEnd + 1);
        int lineStart = lastStart;
        while (lineStart > 0 && text[lineStart - 1] != '\n' && text[lineStart - 1] != '\r')
        {
            lineStart--;
        }

        string indent = text.Substring(lineStart, lastStart - lineStart);
        bool ownLine = indent.Trim().Length == 0 && lineStart > 0;
        return new TextEdit(at, 0, ownLine ? LineEnding(text) + indent + child : child);
    }

    // ── Whole elements ────────────────────────────────────────────────────────

    /// <summary>Removes an element. When it sits on lines of its own, those lines go with it, so no blank line is left behind.</summary>
    /// <param name="text">The text the element was parsed from.</param>
    /// <param name="element">The element.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? DeleteElement(string text, XElement element)
    {
        if (ExtentOf(text, element) is not { } extent)
        {
            return null;
        }

        return extent.OwnLines
            ? new TextEdit(extent.LineStart, extent.AfterLine - extent.LineStart, string.Empty)
            : new TextEdit(extent.Start, extent.End - extent.Start, string.Empty);
    }

    /// <summary>Inserts a copy of an element right after it, on its own line when the original is on one.</summary>
    /// <param name="text">The text the element was parsed from.</param>
    /// <param name="element">The element to copy.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? DuplicateElement(string text, XElement element) =>
        ExtentOf(text, element) is { } extent ? InsertAfter(text, extent, text.Substring(extent.Start, extent.End - extent.Start)) : null;

    /// <summary>Inserts an empty element with the same name as <paramref name="element"/> right after it.</summary>
    /// <param name="text">The text the element was parsed from.</param>
    /// <param name="element">The element the new one follows.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? AddEmptySiblingAfter(string text, XElement element) =>
        ExtentOf(text, element) is { } extent ? InsertAfter(text, extent, "<" + ReadName(text, extent.Start + 1) + "/>") : null;

    /// <summary>Swaps two elements, whatever lies between them. Everything outside the two stays as it was.</summary>
    /// <param name="text">The text both elements were parsed from.</param>
    /// <param name="first">The element that comes first in the text.</param>
    /// <param name="second">The element that comes after it.</param>
    /// <returns>The edit, or <see langword="null"/>.</returns>
    public static TextEdit? SwapElements(string text, XElement first, XElement second)
    {
        if (ExtentOf(text, first) is not { } a || ExtentOf(text, second) is not { } b || a.End > b.Start)
        {
            return null;
        }

        string swapped = string.Concat(text.AsSpan(b.Start, b.End - b.Start), text.AsSpan(a.End, b.Start - a.End), text.AsSpan(a.Start, a.End - a.Start));
        return new TextEdit(a.Start, b.End - a.Start, swapped);
    }

    // Where an element is in the text: from its "<" to just after its end, and whether it fills whole lines (only blanks before it on its
    // first line and after it on its last).
    private readonly record struct Extent(int Start, int End, bool OwnLines, int LineStart, int AfterLine, string LineBreak, string Indent);

    private static Extent? ExtentOf(string text, XElement element)
    {
        if (Locate(text, element) is not { } span)
        {
            return null;
        }

        int start = span.NameStart - 1;
        int end;
        if (span.Empty)
        {
            end = span.TagEnd + 1;
        }
        else
        {
            end = text.IndexOf('>', span.EndTagStart);
            if (end < 0)
            {
                return null;
            }

            end++;
        }

        int lineStart = start;
        while (lineStart > 0 && text[lineStart - 1] != '\n' && text[lineStart - 1] != '\r')
        {
            lineStart--;
        }

        string indent = text.Substring(lineStart, start - lineStart);
        int after = end;
        while (after < text.Length && (text[after] == ' ' || text[after] == '\t'))
        {
            after++;
        }

        string lineBreak = after < text.Length && text[after] == '\r' && after + 1 < text.Length && text[after + 1] == '\n'
            ? "\r\n"
            : after < text.Length && (text[after] == '\n' || text[after] == '\r') ? text[after].ToString() : string.Empty;
        bool ownLines = indent.Trim().Length == 0 && (lineBreak.Length > 0 || after >= text.Length);
        return new Extent(start, end, ownLines, lineStart, after + lineBreak.Length, lineBreak, indent);
    }

    private static TextEdit InsertAfter(string text, Extent extent, string markup)
    {
        if (!extent.OwnLines)
        {
            return new TextEdit(extent.End, 0, markup);
        }

        // A new line with the same indentation, below the element (or above the end of the text when no line break follows).
        return extent.LineBreak.Length > 0
            ? new TextEdit(extent.AfterLine, 0, extent.Indent + markup + extent.LineBreak)
            : new TextEdit(extent.End, 0, LineEnding(text) + extent.Indent + markup);
    }

    /// <summary>Converts a 1-based line and column (as the XML parser counts them) to an offset in the text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <returns>The offset, or -1 when the position is not in the text.</returns>
    internal static int OffsetOf(string text, int line, int column)
    {
        if (line < 1 || column < 1)
        {
            return -1;
        }

        int offset = 0;
        for (int current = 1; current < line; current++)
        {
            // A line ends at \n, \r\n or a lone \r.
            while (offset < text.Length && text[offset] != '\n' && text[offset] != '\r')
            {
                offset++;
            }

            if (offset >= text.Length)
            {
                return -1;
            }

            offset += text[offset] == '\r' && offset + 1 < text.Length && text[offset + 1] == '\n' ? 2 : 1;
        }

        int result = offset + column - 1;
        return result <= text.Length ? result : -1;
    }

    // ── Locating an element ───────────────────────────────────────────────────

    private readonly record struct ElementSpan(int NameStart, int TagEnd, bool Empty, int EndTagStart);

    private static ElementSpan? Locate(string text, XElement element)
    {
        IXmlLineInfo info = element;
        if (!info.HasLineInfo())
        {
            return null;
        }

        int nameStart = OffsetOf(text, info.LineNumber, info.LinePosition);
        if (nameStart < 1 || nameStart >= text.Length || text[nameStart - 1] != '<' || !NameMatches(ReadName(text, nameStart), element.Name.LocalName))
        {
            return null;
        }

        // The ">" that ends the start tag: one inside an attribute value does not count.
        char quote = '\0';
        int i = nameStart;
        for (; i < text.Length; i++)
        {
            char c = text[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                break;
            }
        }

        if (i >= text.Length)
        {
            return null;
        }

        if (text[i - 1] == '/')
        {
            return new ElementSpan(nameStart, i, true, -1);
        }

        int endTag = FindEndTag(text, info.LineNumber, info.LinePosition);
        return endTag < 0 ? null : new ElementSpan(nameStart, i, false, endTag);
    }

    // The offset of the "</" that closes the element starting at the position, found by reading the text as XML.
    private static int FindEndTag(string text, int line, int column)
    {
        try
        {
            using StringReader input = new StringReader(text);
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null, MaxCharactersFromEntities = 10_000_000 };
            using XmlReader reader = XmlReader.Create(input, settings);
            IXmlLineInfo info = (IXmlLineInfo)reader;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && info.LineNumber == line && info.LinePosition == column)
                {
                    int depth = reader.Depth;
                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                        {
                            int at = OffsetOf(text, info.LineNumber, info.LinePosition) - 2;
                            return at >= 0 && at + 1 < text.Length && text[at] == '<' && text[at + 1] == '/' ? at : -1;
                        }
                    }

                    return -1;
                }
            }
        }
        catch (XmlException)
        {
            return -1;
        }

        return -1;
    }

    // ── Small helpers ─────────────────────────────────────────────────────────

    private static string ReadName(string text, int start)
    {
        int end = start;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] != '=' && text[end] != '/' && text[end] != '>')
        {
            end++;
        }

        return text.Substring(start, end - start);
    }

    // A name in the text may carry a prefix; the parsed node only knows the local name.
    private static bool NameMatches(string written, string localName)
    {
        int colon = written.IndexOf(':');
        return string.Equals(colon < 0 ? written : written.Substring(colon + 1), localName, StringComparison.Ordinal);
    }

    private static int SkipWhitespace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }

    private static int BackOverWhitespace(string text, int index, int stopAt)
    {
        while (index > stopAt && char.IsWhiteSpace(text[index - 1]))
        {
            index--;
        }

        return index;
    }

    private static string LineEnding(string text) =>
        text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : text.Contains('\n') ? "\n" : text.Contains('\r') ? "\r" : "\n";

    // Characters an attribute value cannot hold literally. Line breaks and tabs are written as character references so they survive
    // attribute-value normalisation.
    private static string EscapeAttribute(string value, char quote)
    {
        StringBuilder builder = new StringBuilder(value.Length + 8);
        foreach (char c in value)
        {
            switch (c)
            {
                case '&': builder.Append("&amp;"); break;
                case '<': builder.Append("&lt;"); break;
                case '"' when quote == '"': builder.Append("&quot;"); break;
                case '\'' when quote == '\'': builder.Append("&apos;"); break;
                case '\n': builder.Append("&#10;"); break;
                case '\r': builder.Append("&#13;"); break;
                case '\t': builder.Append("&#9;"); break;
                default: builder.Append(c); break;
            }
        }

        return builder.ToString();
    }

    private static string EscapeText(string value)
    {
        StringBuilder builder = new StringBuilder(value.Length + 8);
        foreach (char c in value)
        {
            switch (c)
            {
                case '&': builder.Append("&amp;"); break;
                case '<': builder.Append("&lt;"); break;
                case '>': builder.Append("&gt;"); break;
                case '\r': builder.Append("&#13;"); break;
                default: builder.Append(c); break;
            }
        }

        return builder.ToString();
    }
}
