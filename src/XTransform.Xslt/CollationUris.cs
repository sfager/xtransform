using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>The collations this processor recognises (XSLT 2.0 §3.5, §16.3): the codepoint collation, the HTML case-blind collation and the UCA collation URI.</summary>
internal static class CollationUris
{
    /// <summary>The Unicode codepoint collation.</summary>
    public const string Codepoint = XdmCollation.CodepointUri;

    /// <summary>True when <paramref name="uri"/> names a collation this processor supports.</summary>
    public static bool IsRecognised(string uri) => XdmCollation.TryGet(uri, out _);

    /// <summary>The first URI of a white-space separated list that names a supported collation, or null when there is none.</summary>
    public static string? FirstRecognised(string list)
    {
        foreach (string candidate in list.Split((char[]?)null, System.StringSplitOptions.RemoveEmptyEntries))
        {
            if (IsRecognised(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
