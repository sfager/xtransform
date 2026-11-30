// F&O §7.3.4 — the collation argument of the functions that take one.

using System;
using XTransform.Xdm;

namespace XTransform.XPath.Functions;

/// <summary>Resolves the collation URI given to a function.</summary>
internal static class CollationArgument
{
    /// <summary>
    /// The collation named by <paramref name="argument"/>; FOCH0002 when the processor does not know it.
    /// A relative URI is resolved against the static base URI first (F&amp;O §7.3.4).
    /// </summary>
    public static XdmCollation Resolve(DynamicContext ctx, XdmSequence argument)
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

        if (XdmCollation.TryGet(uri, out XdmCollation collation))
        {
            return collation;
        }

        string? baseUri = ctx.Run.StaticBaseUri;
        if (baseUri is not null
            && Uri.TryCreate(uri.Trim(), UriKind.Relative, out _)
            && Uri.TryCreate(baseUri, UriKind.Absolute, out Uri? absoluteBase)
            && Uri.TryCreate(absoluteBase, uri.Trim(), out Uri? resolved)
            && XdmCollation.TryGet(resolved.AbsoluteUri, out collation))
        {
            return collation;
        }

        throw new XPathDynamicException(
            XPathErrors.FOCH0002,
            $"The collation '{uri}' is not supported",
            default);
    }
}
