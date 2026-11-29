// XSLT 2.0 §20.1 — xsl:character-map. Each named map is resolved to the characters it replaces: the xsl:output-character
// entries of the map itself take priority over those of the maps it names in use-character-maps, and of those a later
// name takes priority over an earlier one. A map at a higher import precedence replaces one of the same name at a lower one.

using System;
using System.Collections.Generic;
using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>Collects the character maps of a stylesheet.</summary>
internal static class CharacterMapCollector
{
    private static readonly char[] s_whitespace = { ' ', '\t', '\r', '\n' };

    /// <summary>Returns each character map, by name, as a table from code point to replacement string.</summary>
    public static IReadOnlyDictionary<QName, IReadOnlyDictionary<int, string>> Collect(StylesheetAssembly assembly)
    {
        Dictionary<QName, StylesheetElement> elements = new Dictionary<QName, StylesheetElement>();
        Dictionary<QName, int> precedence = new Dictionary<QName, int>();
        for (int m = 0; m < assembly.Modules.Count; m++)
        {
            StylesheetModuleEntry entry = assembly.Modules[m];
            if (!entry.Module.IsFullStylesheet)
            {
                continue;
            }

            foreach (StylesheetNode child in entry.Module.Root.Children)
            {
                if (child is StylesheetElement element
                    && element.IsXsltElement
                    && element.Name.LocalName == "character-map"
                    && GetAttribute(element, "name") is string nameValue
                    && LexicalQNameParser.TryResolve(nameValue.Trim(), element.InScopeNamespaces, out QName name, out _)
                    && (!elements.ContainsKey(name) || precedence[name] < entry.ImportPrecedence))
                {
                    elements[name] = element;
                    precedence[name] = entry.ImportPrecedence;
                }
            }
        }

        Dictionary<QName, IReadOnlyDictionary<int, string>> result = new Dictionary<QName, IReadOnlyDictionary<int, string>>();
        foreach (QName name in elements.Keys)
        {
            Resolve(name, elements, result, new HashSet<QName>());
        }

        return result;
    }

    /// <summary>
    /// Merges the maps named by the whitespace-separated <paramref name="names"/> (resolved in <paramref name="scope"/>) into
    /// <paramref name="into"/>, a later map taking priority over an earlier one.
    /// </summary>
    public static void Merge(
        string names,
        NamespaceBindings scope,
        IReadOnlyDictionary<QName, IReadOnlyDictionary<int, string>> maps,
        Dictionary<int, string> into)
    {
        foreach (string token in names.Split(s_whitespace, StringSplitOptions.RemoveEmptyEntries))
        {
            if (LexicalQNameParser.TryResolve(token, scope, out QName name, out _) && maps.TryGetValue(name, out IReadOnlyDictionary<int, string>? map))
            {
                foreach (KeyValuePair<int, string> entry in map)
                {
                    into[entry.Key] = entry.Value;
                }
            }
        }
    }

    private static IReadOnlyDictionary<int, string> Resolve(
        QName name,
        Dictionary<QName, StylesheetElement> elements,
        Dictionary<QName, IReadOnlyDictionary<int, string>> done,
        HashSet<QName> visiting)
    {
        if (done.TryGetValue(name, out IReadOnlyDictionary<int, string>? known))
        {
            return known;
        }

        Dictionary<int, string> table = new Dictionary<int, string>();

        // A map that reaches itself is XTSE1600, reported elsewhere; here the cycle is just cut.
        if (!visiting.Add(name) || !elements.TryGetValue(name, out StylesheetElement? element))
        {
            return table;
        }

        if (GetAttribute(element, "use-character-maps") is string used)
        {
            foreach (string token in used.Split(s_whitespace, StringSplitOptions.RemoveEmptyEntries))
            {
                if (LexicalQNameParser.TryResolve(token, element.InScopeNamespaces, out QName target, out _))
                {
                    foreach (KeyValuePair<int, string> entry in Resolve(target, elements, done, visiting))
                    {
                        table[entry.Key] = entry.Value;
                    }
                }
            }
        }

        foreach (StylesheetNode child in element.Children)
        {
            if (child is StylesheetElement mapping
                && mapping.IsXsltElement
                && mapping.Name.LocalName == "output-character"
                && GetAttribute(mapping, "character") is string character
                && GetAttribute(mapping, "string") is string replacement
                && character.Length > 0
                && (character.Length == 1 || (character.Length == 2 && char.IsHighSurrogate(character[0]) && char.IsLowSurrogate(character[1]))))
            {
                table[char.ConvertToUtf32(character, 0)] = replacement;
            }
        }

        visiting.Remove(name);
        done[name] = table;
        return table;
    }

    private static string? GetAttribute(StylesheetElement element, string localName)
    {
        foreach (StylesheetAttribute attribute in element.Attributes)
        {
            if (attribute.Name.NamespaceUri.Length == 0 && string.Equals(attribute.Name.LocalName, localName, StringComparison.Ordinal))
            {
                return attribute.Value;
            }
        }

        return null;
    }
}
