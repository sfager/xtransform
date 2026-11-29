// XPath 2.0 §2.1.1 (statically known collations), F&O §7.3 (collations), XSLT 2.0 §3.5 and §13.1.3.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace XTransform.Xdm;

/// <summary>
/// A named rule for comparing strings: the Unicode codepoint collation, the HTML case-blind collation, or a collation
/// for a language and strength (the <c>http://www.w3.org/2013/collation/UCA</c> form). Instances are immutable and shared.
/// </summary>
internal abstract class XdmCollation : IComparer<string>
{
    /// <summary>The URI of the Unicode codepoint collation (F&amp;O §7.3.1).</summary>
    public const string CodepointUri = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    /// <summary>The URI of the HTML ASCII case-blind collation (F&amp;O 3.0 §5.3.3).</summary>
    public const string HtmlAsciiCaseInsensitiveUri = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    private const string UcaUri = "http://www.w3.org/2013/collation/UCA";

    /// <summary>Initializes a collation with its URI.</summary>
    protected XdmCollation(string uri) => Uri = uri;

    /// <summary>The Unicode codepoint collation, the default collation unless a stylesheet says otherwise.</summary>
    public static XdmCollation Codepoint { get; } = new CodepointCollation();

    /// <summary>The collation URI.</summary>
    public string Uri { get; }

    /// <summary>True for the codepoint collation, where the faster ordinal operations give the same answer.</summary>
    public virtual bool IsCodepoint => false;

    /// <summary>Compares two strings: negative, zero or positive.</summary>
    public abstract int Compare(string? x, string? y);

    /// <summary>True when the two strings are equal under the collation.</summary>
    public virtual bool Equal(string x, string y) => Compare(x, y) == 0;

    /// <summary>A string that is the same for two strings exactly when they are equal under the collation (for grouping and keys).</summary>
    public abstract string GetKey(string value);

    /// <summary>
    /// Finds the first place where <paramref name="sub"/> occurs in <paramref name="value"/> as a run of the collation's units, giving the
    /// start and length of the match in <paramref name="value"/>; false when there is none.
    /// </summary>
    public virtual bool TryFind(string value, string sub, out int start, out int length)
    {
        // A substring matches when the collation finds it equal to some run of the string; the shortest such run at the earliest start.
        for (int i = 0; i <= value.Length; i++)
        {
            for (int n = 0; i + n <= value.Length; n++)
            {
                if (Equal(value.Substring(i, n), sub))
                {
                    start = i;
                    length = n;
                    return true;
                }
            }
        }

        start = 0;
        length = 0;
        return false;
    }

    /// <summary>True when <paramref name="value"/> starts with <paramref name="sub"/> under the collation.</summary>
    public virtual bool StartsWith(string value, string sub)
    {
        for (int n = 0; n <= value.Length; n++)
        {
            if (Equal(value.Substring(0, n), sub))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="value"/> ends with <paramref name="sub"/> under the collation.</summary>
    public virtual bool EndsWith(string value, string sub)
    {
        for (int n = 0; n <= value.Length; n++)
        {
            if (Equal(value.Substring(value.Length - n), sub))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Looks up a collation by URI (surrounding white space is ignored); false when the processor does not know it.</summary>
    public static bool TryGet(string uri, out XdmCollation collation)
    {
        string trimmed = uri.Trim();
        if (string.Equals(trimmed, CodepointUri, StringComparison.Ordinal))
        {
            collation = Codepoint;
            return true;
        }

        if (string.Equals(trimmed, HtmlAsciiCaseInsensitiveUri, StringComparison.Ordinal))
        {
            collation = HtmlCaseBlind.Instance;
            return true;
        }

        if (trimmed.StartsWith(UcaUri, StringComparison.Ordinal))
        {
            Uca? uca = Uca.TryCreate(trimmed);
            if (uca is not null)
            {
                collation = uca;
                return true;
            }
        }

        collation = Codepoint;
        return false;
    }

    /// <summary>Compares by Unicode code point, not by UTF-16 unit.</summary>
    internal static int CompareCodepoints(string a, string b)
    {
        int i = 0;
        int j = 0;
        while (i < a.Length && j < b.Length)
        {
            int ca = char.IsHighSurrogate(a[i]) && i + 1 < a.Length && char.IsLowSurrogate(a[i + 1])
                ? char.ConvertToUtf32(a[i], a[i + 1])
                : a[i];
            int cb = char.IsHighSurrogate(b[j]) && j + 1 < b.Length && char.IsLowSurrogate(b[j + 1])
                ? char.ConvertToUtf32(b[j], b[j + 1])
                : b[j];
            if (ca != cb)
            {
                return ca < cb ? -1 : 1;
            }

            i += ca > 0xFFFF ? 2 : 1;
            j += cb > 0xFFFF ? 2 : 1;
        }

        return (a.Length - i).CompareTo(b.Length - j);
    }

    private sealed class CodepointCollation : XdmCollation
    {
        public CodepointCollation()
            : base(CodepointUri)
        {
        }

        public override bool IsCodepoint => true;

        public override int Compare(string? x, string? y) => CompareCodepoints(x ?? string.Empty, y ?? string.Empty);

        public override bool Equal(string x, string y) => string.Equals(x, y, StringComparison.Ordinal);

        public override string GetKey(string value) => value;

        public override bool TryFind(string value, string sub, out int start, out int length)
        {
#pragma warning disable CA2249 // string.Contains(string, StringComparison) is not in the netstandard2.0 surface
            int index = value.IndexOf(sub, StringComparison.Ordinal);
#pragma warning restore CA2249
            start = index < 0 ? 0 : index;
            length = index < 0 ? 0 : sub.Length;
            return index >= 0;
        }

        public override bool StartsWith(string value, string sub) => value.StartsWith(sub, StringComparison.Ordinal);

        public override bool EndsWith(string value, string sub) => value.EndsWith(sub, StringComparison.Ordinal);
    }

    // F&O 3.0 §5.3.3: the same as the codepoint collation except that the ASCII letters a-z are treated as A-Z.
    private sealed class HtmlCaseBlind : XdmCollation
    {
        public HtmlCaseBlind()
            : base(HtmlAsciiCaseInsensitiveUri)
        {
        }

        public static HtmlCaseBlind Instance { get; } = new HtmlCaseBlind();

        public override int Compare(string? x, string? y) =>
            CompareCodepoints(Fold(x ?? string.Empty), Fold(y ?? string.Empty));

        public override bool Equal(string x, string y) => string.Equals(Fold(x), Fold(y), StringComparison.Ordinal);

        public override string GetKey(string value) => Fold(value);

        public override bool TryFind(string value, string sub, out int start, out int length)
        {
#pragma warning disable CA2249 // string.Contains(string, StringComparison) is not in the netstandard2.0 surface
            int index = Fold(value).IndexOf(Fold(sub), StringComparison.Ordinal);
#pragma warning restore CA2249
            start = index < 0 ? 0 : index;
            length = index < 0 ? 0 : sub.Length;
            return index >= 0;
        }

        public override bool StartsWith(string value, string sub) => Fold(value).StartsWith(Fold(sub), StringComparison.Ordinal);

        public override bool EndsWith(string value, string sub) => Fold(value).EndsWith(Fold(sub), StringComparison.Ordinal);

        private static string Fold(string s)
        {
            StringBuilder? sb = null;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 'a' && c <= 'z')
                {
                    sb ??= new StringBuilder(s);
                    sb[i] = (char)(c - 32);
                }
            }

            return sb is null ? s : sb.ToString();
        }
    }

    // The UCA collation URI of F&O 3.0 §5.3.4: a language and a strength; other parameters are accepted and ignored. A language the
    // runtime does not know falls back to the invariant culture when fallback=yes (the default).
    private sealed class Uca : XdmCollation
    {
        private static readonly char[] s_separators = { (char)59 };
        private readonly CompareInfo _info;
        private readonly CompareOptions _options;

        private Uca(string uri, CompareInfo info, CompareOptions options)
            : base(uri)
        {
            _info = info;
            _options = options;
        }

        public static Uca? TryCreate(string uri)
        {
            int q = uri.IndexOf('?');
            string rest = q < 0 ? string.Empty : uri.Substring(q + 1);
            if (q < 0 && uri.Length != UcaUri.Length)
            {
                return null;
            }

            if (q >= 0 && q != UcaUri.Length)
            {
                return null;
            }

            string? lang = null;
            string strength = "tertiary";
            bool fallback = true;
            foreach (string part in rest.Split(s_separators, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0)
                {
                    return null;
                }

                string name = part.Substring(0, eq);
                string value = part.Substring(eq + 1);
                switch (name)
                {
                    case "lang":
                        lang = value;
                        break;
                    case "strength":
                        strength = value;
                        break;
                    case "fallback":
                        fallback = value != "no";
                        break;
                    case "caseFirst":
                    case "caseLevel":
                    case "alternate":
                    case "backwards":
                    case "normalization":
                    case "numeric":
                    case "maxVariable":
                    case "reorder":
                        break;
                    default:
                        return null;
                }
            }

            CompareInfo info = CultureInfo.InvariantCulture.CompareInfo;
            if (!string.IsNullOrEmpty(lang))
            {
                try
                {
                    info = CultureInfo.GetCultureInfo(lang!).CompareInfo;
                }
                catch (CultureNotFoundException)
                {
                    if (!fallback)
                    {
                        return null;
                    }
                }
            }

            CompareOptions options;
            switch (strength)
            {
                case "primary":
                case "1":
                    options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;
                    break;
                case "secondary":
                case "2":
                    options = CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;
                    break;
                case "tertiary":
                case "3":
                case "identical":
                case "5":
                case "quaternary":
                case "4":
                    options = CompareOptions.None;
                    break;
                default:
                    return null;
            }

            return new Uca(uri, info, options);
        }

        public override int Compare(string? x, string? y)
        {
            int c = _info.Compare(x ?? string.Empty, y ?? string.Empty, _options);
            return c < 0 ? -1 : c > 0 ? 1 : 0;
        }

        public override string GetKey(string value)
        {
#if NET5_0_OR_GREATER
            // The sort key bytes are equal exactly when the strings compare equal.
            byte[] key = new byte[_info.GetSortKeyLength(value, _options)];
            _info.GetSortKey(value.AsSpan(), key, _options);
            return Convert.ToBase64String(key);
#else
            return Convert.ToBase64String(_info.GetSortKey(value, _options).KeyData);
#endif
        }
    }
}
