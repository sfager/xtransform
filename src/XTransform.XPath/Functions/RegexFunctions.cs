// F&O §7.6 — XPath 2.0 regex functions: fn:matches, fn:replace, fn:tokenize.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using XTransform.Xdm;
using XTransform.Xdm.Iterators;

namespace XTransform.XPath.Functions;

/// <summary>
/// Implementations of the F&amp;O §7.6 XPath 2.0 regular expression functions:
/// fn:matches, fn:replace, fn:tokenize.
/// The XPath 2.0 / XSD regex dialect is translated to .NET
/// <see cref="System.Text.RegularExpressions.Regex"/> by <see cref="XPathRegexTranslator"/>.
/// </summary>
// F&O §7.6
internal static class RegexFunctions
{
    // Compiled Regex cache keyed by "pattern\x00flags".
    // Uses a string key rather than a ValueTuple to avoid the net462 ValueTuple dependency.
    // Static: shared across all runs; patterns are immutable so thread-safe.
    private static readonly ConcurrentDictionary<string, Regex>
        s_regexCache = new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);

    // The same cache for patterns used without flags (the usual case), looked up by the pattern itself so a call allocates no key.
    private static readonly ConcurrentDictionary<string, Regex>
        s_regexCacheNoFlags = new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);

    // A cache that grows without bound is a leak in a long-lived process that sees many different patterns; past this size it is emptied.
    private const int MaxCachedPatterns = 2000;

    // What a call to fn:replace or fn:tokenize needs to know about a pattern, worked out once per Regex instead of on every call.
    private sealed class RegexMeta
    {
        public RegexMeta(bool matchesEmpty, int groupCount)
        {
            MatchesEmpty = matchesEmpty;
            GroupCount = groupCount;
        }

        public bool MatchesEmpty { get; }

        public int GroupCount { get; }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Regex, RegexMeta> s_meta =
        new System.Runtime.CompilerServices.ConditionalWeakTable<Regex, RegexMeta>();

    private static RegexMeta MetaOf(Regex rx) =>
        s_meta.GetValue(rx, r => new RegexMeta(r.IsMatch(string.Empty), r.GetGroupNumbers().Length - 1));

    // Parsed replacement strings (the same few strings are used for every item of a loop); emptied past the same bound as the patterns.
    private static readonly ConcurrentDictionary<string, List<ReplacementPart>>
        s_replacementCache = new ConcurrentDictionary<string, List<ReplacementPart>>(StringComparer.Ordinal);

    private static List<ReplacementPart> ParseReplacementCached(string replacement)
    {
        if (s_replacementCache.TryGetValue(replacement, out List<ReplacementPart>? cached))
        {
            return cached;
        }

        List<ReplacementPart> parts = ParseReplacement(replacement, default);
        if (s_replacementCache.Count >= MaxCachedPatterns)
        {
            s_replacementCache.Clear();
        }

        s_replacementCache.TryAdd(replacement, parts);
        return parts;
    }

    // =========================================================================
    // F&O §7.6.2 — fn:matches
    // =========================================================================

    /// <summary>
    /// Implements fn:matches($input as xs:string?, $pattern as xs:string) as xs:boolean.
    /// </summary>
    // F&O §7.6.2
    internal static IXdmIterator FnMatches2(DynamicContext ctx, XdmSequence[] args)
    {
        string input = StringArgOrEmpty(args[0]);
        string pattern = RequiredString(args[1]);
        Regex rx = GetOrCompile(pattern, string.Empty, default);
        bool matched = rx.IsMatch(input);
        return new SingleItemIterator(XdmAtomicValue.Boolean(matched));
    }

    /// <summary>
    /// Implements fn:matches($input as xs:string?, $pattern as xs:string,
    /// $flags as xs:string) as xs:boolean.
    /// </summary>
    // F&O §7.6.2
    internal static IXdmIterator FnMatches3(DynamicContext ctx, XdmSequence[] args)
    {
        string input = StringArgOrEmpty(args[0]);
        string pattern = RequiredString(args[1]);
        string flags = RequiredString(args[2]);
        Regex rx = GetOrCompile(pattern, flags, default);
        bool matched = rx.IsMatch(input);
        return new SingleItemIterator(XdmAtomicValue.Boolean(matched));
    }

    // =========================================================================
    // F&O §7.6.3 — fn:replace
    // =========================================================================

    /// <summary>
    /// Implements fn:replace($input as xs:string?, $pattern as xs:string,
    /// $replacement as xs:string) as xs:string.
    /// </summary>
    // F&O §7.6.3
    internal static IXdmIterator FnReplace3(DynamicContext ctx, XdmSequence[] args)
    {
        return ReplaceImpl(args[0], args[1], args[2], null);
    }

    /// <summary>
    /// Implements fn:replace($input as xs:string?, $pattern as xs:string,
    /// $replacement as xs:string, $flags as xs:string) as xs:string.
    /// </summary>
    // F&O §7.6.3
    internal static IXdmIterator FnReplace4(DynamicContext ctx, XdmSequence[] args)
    {
        return ReplaceImpl(args[0], args[1], args[2], args[3]);
    }

    private static SingleItemIterator ReplaceImpl(
        XdmSequence inputSeq, XdmSequence patternSeq, XdmSequence replacementSeq,
        XdmSequence? flagsSeq)
    {
        string input = StringArgOrEmpty(inputSeq);
        string pattern = RequiredString(patternSeq);
        string replacement = RequiredString(replacementSeq);
        string flags = flagsSeq is null ? string.Empty : RequiredString(flagsSeq);

        Regex rx = GetOrCompile(pattern, flags, default);

        // F&O §7.6.3: if the pattern matches the empty string it is a dynamic error FORX0003.
        RegexMeta meta = MetaOf(rx);
        if (meta.MatchesEmpty)
        {
            throw new XPathDynamicException(
                XPathErrors.FORX0003,
                "fn:replace: the regular expression pattern matches the empty string.",
                default);
        }

        // F&O §7.6.3: parse the replacement string, then build each replacement from its match.
        List<ReplacementPart> parts = ParseReplacementCached(replacement);
        int groupCount = meta.GroupCount;
        string result = rx.Replace(input, match => ApplyReplacement(match, parts, groupCount));
        return new SingleItemIterator(XdmAtomicValue.String(result));
    }

    // =========================================================================
    // F&O §7.6.4 — fn:tokenize
    // =========================================================================

    /// <summary>
    /// Implements fn:tokenize($input as xs:string?, $pattern as xs:string) as xs:string*.
    /// </summary>
    // F&O §7.6.4
    internal static IXdmIterator FnTokenize2(DynamicContext ctx, XdmSequence[] args)
    {
        return TokenizeImpl(args[0], args[1], null);
    }

    /// <summary>
    /// Implements fn:tokenize($input as xs:string?, $pattern as xs:string,
    /// $flags as xs:string) as xs:string*.
    /// </summary>
    // F&O §7.6.4
    internal static IXdmIterator FnTokenize3(DynamicContext ctx, XdmSequence[] args)
    {
        return TokenizeImpl(args[0], args[1], args[2]);
    }

    private static IXdmIterator TokenizeImpl(
        XdmSequence inputSeq, XdmSequence patternSeq, XdmSequence? flagsSeq)
    {
        string input = StringArgOrEmpty(inputSeq);
        string pattern = RequiredString(patternSeq);
        string flags = flagsSeq is null ? string.Empty : RequiredString(flagsSeq);

        Regex rx = GetOrCompile(pattern, flags, default);

        // F&O §7.6.4: if the pattern matches the empty string it is a dynamic error FORX0003.
        RegexMeta meta = MetaOf(rx);
        if (meta.MatchesEmpty)
        {
            throw new XPathDynamicException(
                XPathErrors.FORX0003,
                "fn:tokenize: the regular expression pattern matches the empty string.",
                default);
        }

        // F&O §7.6.4: if the input is the empty string, the result is the empty sequence.
        if (input.Length == 0)
        {
            return EmptyIterator.Instance;
        }

        // Regex.Split preserves empty tokens; F&O §7.6.4 preserves them too.
        string[] tokens = rx.Split(input);

        // F&O §7.6.4: empty last token due to trailing separator is NOT discarded by the spec.
        // However, if input ends with the separator, Regex.Split adds an extra empty string
        // which is consistent with the spec (the token after the final separator is empty).
        int count = tokens.Length;
        XdmItem[] items = new XdmItem[count];
        for (int i = 0; i < count; i++)
        {
            items[i] = XdmAtomicValue.String(tokens[i]);
        }

        return new ArrayIterator(items);
    }

    // =========================================================================
    // Shared helpers
    // =========================================================================

    /// <summary>
    /// Returns the compiled <see cref="Regex"/> for the given XPath pattern and flags,
    /// using the static cache. The cache key is "pattern\x00flags".
    /// </summary>
    // F&O §7.6
    internal static Regex GetOrCompile(string xpathPattern, string flags, SourceSpan location)
    {
        bool noFlags = flags.Length == 0;
        if (noFlags && s_regexCacheNoFlags.TryGetValue(xpathPattern, out Regex? cachedNoFlags))
        {
            return cachedNoFlags;
        }

        // Use '\x00' (NUL) as separator since it cannot appear in XPath patterns.
        string key = xpathPattern + "\x00" + flags;
        if (s_regexCache.TryGetValue(key, out Regex? cached))
        {
            return cached;
        }

        string dotNetPattern;
        RegexOptions options;
        XPathRegexTranslator.Translate(xpathPattern, flags, location, out dotNetPattern, out options);

        // Add RegexOptions.Compiled for net8.0+ hot paths where it is beneficial.
        // On .NET Framework 4.6.2 this still works but may be slightly slower to construct.
#if NET8_0_OR_GREATER
        options |= RegexOptions.Compiled;
#endif

        Regex rx;
        try
        {
            rx = new Regex(dotNetPattern, options);
        }
        catch (ArgumentException ex)
        {
            throw new XPathDynamicException(
                XPathErrors.FORX0002,
                "Invalid regular expression pattern: " + ex.Message,
                location);
        }

        // Store in cache; if another thread already stored a value, that is fine — use the cached one.
        if (s_regexCache.Count >= MaxCachedPatterns)
        {
            s_regexCache.Clear();
            s_regexCacheNoFlags.Clear();
        }

        s_regexCache.TryAdd(key, rx);
        if (noFlags)
        {
            s_regexCacheNoFlags.TryAdd(xpathPattern, rx);
        }

        return rx;
    }

    /// <summary>A piece of a parsed replacement string: literal text, or the digits that follow a <c>$</c>.</summary>
    private readonly struct ReplacementPart
    {
        public ReplacementPart(string? text, string? digits)
        {
            Text = text;
            Digits = digits;
        }

        public string? Text { get; }

        public string? Digits { get; }
    }

    /// <summary>
    /// Parses an XPath 2.0 replacement string (F&amp;O §7.6.3): <c>$N</c> is a captured group (<c>$0</c> the whole match),
    /// backslash-dollar a literal dollar sign, two backslashes a literal backslash; a <c>$</c> not followed by a digit, or any other escape, is FORX0004.
    /// </summary>
    // F&O §7.6.3
    private static List<ReplacementPart> ParseReplacement(string replacement, SourceSpan location)
    {
        List<ReplacementPart> parts = new List<ReplacementPart>();
        StringBuilder literal = new StringBuilder();
        int i = 0;
        while (i < replacement.Length)
        {
            char c = replacement[i];
            if (c == (char)92)
            {
                if (i + 1 >= replacement.Length)
                {
                    throw new XPathDynamicException(XPathErrors.FORX0004, "Trailing backslash in fn:replace replacement string.", location);
                }

                char next = replacement[i + 1];
                if (next != '$' && next != (char)92)
                {
                    throw new XPathDynamicException(
                        XPathErrors.FORX0004,
                        "Invalid escape '" + (char)92 + next + "' in fn:replace replacement string; only a backslash before a dollar sign or a backslash is valid",
                        location);
                }

                literal.Append(next);
                i += 2;
            }
            else if (c == '$')
            {
                if (i + 1 >= replacement.Length)
                {
                    throw new XPathDynamicException(
                        XPathErrors.FORX0004,
                        "Trailing '$' in fn:replace replacement string; '$' must be followed by a digit.",
                        location);
                }

                if (replacement[i + 1] < '0' || replacement[i + 1] > '9')
                {
                    throw new XPathDynamicException(
                        XPathErrors.FORX0004,
                        $"'$' in fn:replace replacement string must be followed by a digit (0-9), not '{replacement[i + 1]}'.",
                        location);
                }

                int end = i + 1;
                while (end < replacement.Length && replacement[end] >= '0' && replacement[end] <= '9')
                {
                    end++;
                }

                if (literal.Length > 0)
                {
                    parts.Add(new ReplacementPart(literal.ToString(), null));
                    literal.Clear();
                }

                parts.Add(new ReplacementPart(null, replacement.Substring(i + 1, end - i - 1)));
                i = end;
            }
            else
            {
                literal.Append(c);
                i++;
            }
        }

        if (literal.Length > 0)
        {
            parts.Add(new ReplacementPart(literal.ToString(), null));
        }

        return parts;
    }

    /// <summary>
    /// Builds the replacement for one match. A <c>$</c> followed by several digits takes as many of them as still name an existing group
    /// (the rest are literal digits); a group that does not exist, or did not take part in the match, is the empty string (F&amp;O §7.6.3).
    /// </summary>
    // F&O §7.6.3
    private static string ApplyReplacement(Match match, List<ReplacementPart> parts, int groupCount)
    {
        StringBuilder sb = new StringBuilder();
        foreach (ReplacementPart part in parts)
        {
            if (part.Digits is null)
            {
                sb.Append(part.Text);
                continue;
            }

            string digits = part.Digits;
            int n = digits[0] - '0';
            int used = 1;
            while (used < digits.Length)
            {
                int longer = (n * 10) + (digits[used] - '0');
                if (longer > groupCount)
                {
                    break;
                }

                n = longer;
                used++;
            }

            if (n <= groupCount)
            {
                sb.Append(match.Groups[n].Value);
            }

            sb.Append(digits, used, digits.Length - used);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Returns the string value of the first item in <paramref name="seq"/>,
    /// or <see cref="string.Empty"/> if the sequence is empty.
    /// Used for the optional xs:string? input parameter per F&amp;O §7.6.
    /// </summary>
    // F&O §7.6.2: empty sequence input is treated as the empty string.
    private static string StringArgOrEmpty(XdmSequence seq)
    {
        XdmItem? item = seq.FirstOrNull();
        return item is null ? string.Empty : item.GetStringValue();
    }

    /// <summary>
    /// Returns the string value of the first item in <paramref name="seq"/>.
    /// Used for required string parameters.
    /// </summary>
    private static string RequiredString(XdmSequence seq)
    {
        XdmItem? item = seq.FirstOrNull();
        return item is null ? string.Empty : item.GetStringValue();
    }
}
