using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace XTransform.Tests.Stylesheets;

/// <summary>
/// Brings two serializations of the same result to one form, for the real-world cases whose output cannot be identical byte
/// for byte (P5-09). Each step removes a difference that the specifications leave to the processor; see
/// <c>Stylesheets/RealWorld/README.md</c> for the list and the reason for each. Nothing here hides a difference in the
/// element structure, the attribute values or the text.
/// </summary>
internal static class RealWorldNormaliser
{
    // A tag, a comment or a processing instruction. A quoted attribute value may hold a ">" (the HTML method writes one).
    private static readonly Regex s_markup = new Regex(@"<(?:[^<>""']|""[^""]*""|'[^']*')*>", RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex s_attribute = new Regex(@"([^\s=/>]+)(?:\s*=\s*(""[^""]*""|'[^']*'))?", RegexOptions.Compiled);

    private static readonly Regex s_characterReference = new Regex(@"&#(x[0-9A-Fa-f]+|[0-9]+);", RegexOptions.Compiled);

    // The values generate-id() gives: this engine's d1n12, the reference processor's ID0EZB.
    private static readonly Regex s_generatedId = new Regex(@"(?<![A-Za-z0-9_-])(?:d\d+n\d+|ID[0-9A-Z]{3,8})(?![A-Za-z0-9_-])", RegexOptions.Compiled);

    /// <summary>
    /// Normalises <paramref name="text"/>. <paramref name="renumberGeneratedIds"/> also replaces generate-id() values;
    /// <paramref name="ignoreIndentation"/> drops whitespace-only text between tags, for output of <c>indent="yes"</c>, whose
    /// whitespace the serializer chooses (Serialization 2.0 §7.1).
    /// </summary>
    internal static string Normalise(string text, bool renumberGeneratedIds, bool ignoreIndentation = false)
    {
        // The line break of an indenting writer follows the platform of the reference run (CR LF on Windows).
        text = text.Replace("\r\n", "\n");
        StringBuilder result = new StringBuilder(text.Length);
        int position = 0;
        foreach (Match markup in s_markup.Matches(text))
        {
            result.Append(Content(text.Substring(position, markup.Index - position), ignoreIndentation));
            result.Append(NormaliseMarkup(markup.Value));
            position = markup.Index + markup.Length;
        }

        result.Append(Content(text.Substring(position), ignoreIndentation));
        string normalised = result.ToString();
        return renumberGeneratedIds ? RenumberGeneratedIds(normalised) : normalised;
    }

    private static string Content(string text, bool ignoreIndentation) =>
        ignoreIndentation && text.Trim().Length == 0 ? string.Empty : DecodeCharacterReferences(text);

    private static string NormaliseMarkup(string markup)
    {
        if (markup.StartsWith("<?xml ", StringComparison.Ordinal))
        {
            // The encoding name in the XML declaration: UTF-8 and utf-8 name the same encoding.
            return Regex.Replace(markup, @"encoding=""([^""]*)""", m => "encoding=\"" + m.Groups[1].Value.ToLowerInvariant() + "\"");
        }

        if (markup.StartsWith("<!", StringComparison.Ordinal) || markup.StartsWith("<?", StringComparison.Ordinal))
        {
            return markup;
        }

        bool closing = markup.StartsWith("</", StringComparison.Ordinal);
        string inner = markup.Substring(closing ? 2 : 1, markup.Length - (closing ? 3 : 2)).Trim();
        bool selfClosing = !closing && inner.Length > 0 && inner[inner.Length - 1] == '/';
        if (selfClosing)
        {
            inner = inner.Substring(0, inner.Length - 1).TrimEnd();
        }

        int nameEnd = 0;
        while (nameEnd < inner.Length && !char.IsWhiteSpace(inner[nameEnd]))
        {
            nameEnd++;
        }

        // The case of an HTML element name (<META> or <meta>), and the case of a charset name, are not significant.
        string name = inner.Substring(0, nameEnd).ToLowerInvariant();
        List<KeyValuePair<string, string>> attributes = new List<KeyValuePair<string, string>>();
        foreach (Match attribute in s_attribute.Matches(inner.Substring(nameEnd)))
        {
            string value = attribute.Groups[2].Success ? attribute.Groups[2].Value : string.Empty;
            string key = attribute.Groups[1].Value;
            if (value.Length > 0)
            {
                value = value[0] + DecodeCharacterReferences(value.Substring(1, value.Length - 2)) + value[value.Length - 1];
            }

            if (string.Equals(key, "content", StringComparison.OrdinalIgnoreCase))
            {
                value = Regex.Replace(value, "charset=[A-Za-z0-9_-]+", m => m.Value.ToLowerInvariant());
            }

            attributes.Add(new KeyValuePair<string, string>(key, value));
        }

        // The order of the attributes and of the namespace declarations is not significant (data model §6.2).
        attributes.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        StringBuilder text = new StringBuilder("<");
        text.Append(closing ? "/" : string.Empty).Append(name);
        foreach (KeyValuePair<string, string> attribute in attributes)
        {
            text.Append(' ').Append(attribute.Key);
            if (attribute.Value.Length > 0)
            {
                text.Append('=').Append(attribute.Value);
            }
        }

        return text.Append(selfClosing ? "/>" : ">").ToString();
    }

    // A character outside ASCII that the encoding cannot hold is written as a numeric reference; the spelling (&#8220; or
    // &#x201C;) is the serializer's choice (Serialization §5). Characters that XML markup needs stay as they are.
    private static string DecodeCharacterReferences(string text)
    {
        return s_characterReference.Replace(text, match =>
        {
            string digits = match.Groups[1].Value;
            int codePoint = digits[0] == 'x'
                ? Convert.ToInt32(digits.Substring(1), 16)
                : int.Parse(digits, CultureInfo.InvariantCulture);
            return codePoint >= 0x80 && codePoint <= 0x10FFFF && (codePoint < 0xD800 || codePoint > 0xDFFF)
                ? char.ConvertFromUtf32(codePoint)
                : match.Value;
        });
    }

    // generate-id() returns a string that is unique to the node and otherwise processor-dependent (XSLT 2.0 §16.4.1). The
    // values are renamed in the order they first occur, so that two outputs agree when they link the same nodes.
    private static string RenumberGeneratedIds(string text)
    {
        Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
        return s_generatedId.Replace(text, match =>
        {
            if (!names.TryGetValue(match.Value, out string? name))
            {
                name = "generated-id-" + (names.Count + 1).ToString(CultureInfo.InvariantCulture);
                names[match.Value] = name;
            }

            return name;
        });
    }
}
