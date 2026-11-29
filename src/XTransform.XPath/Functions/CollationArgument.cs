// F&O §7.3.4 — the collation argument of the functions that take one.

using XTransform.Xdm;

namespace XTransform.XPath.Functions;

/// <summary>Resolves the collation URI given to a function.</summary>
internal static class CollationArgument
{
    /// <summary>The collation named by <paramref name="argument"/>; FOCH0002 when the processor does not know it.</summary>
    public static XdmCollation Resolve(XdmSequence argument)
    {
        XdmItem? item = argument.FirstOrNull();
        if (item is null)
        {
            return XdmCollation.Codepoint;
        }

        string uri = item.GetStringValue();

        // Implementation-defined: an empty URI (the static base URI itself, which names no collation) is taken as the default of the
        // codepoint collation rather than raising FOCH0002.
        if (uri.Trim().Length == 0)
        {
            return XdmCollation.Codepoint;
        }

        if (!XdmCollation.TryGet(uri, out XdmCollation collation))
        {
            throw new XPathDynamicException(
                XPathErrors.FOCH0002,
                $"The collation '{uri}' is not supported",
                default);
        }

        return collation;
    }
}
