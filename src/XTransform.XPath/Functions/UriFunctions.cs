// F&O §8.1 — fn:resolve-uri and fn:static-base-uri.

using System;
using XTransform.Xdm;
using XTransform.Xdm.Iterators;

namespace XTransform.XPath.Functions;

internal static class UriFunctions
{
    /// <summary>fn:resolve-uri($relative as xs:string?) as xs:anyURI? — against the static base URI.</summary>
    internal static IXdmIterator FnResolveUri1(DynamicContext ctx, XdmSequence[] args)
    {
        string? baseUri = ctx.Run.StaticBaseUri;
        if (baseUri is null)
        {
            if (args[0].FirstOrNull() is null)
            {
                return EmptyIterator.Instance;
            }

            throw new XPathDynamicException(
                XPathErrors.FONS0005,
                "fn:resolve-uri: the static base URI is not defined",
                SourceSpan.None);
        }

        return Resolve(args[0], baseUri);
    }

    /// <summary>fn:resolve-uri($relative as xs:string?, $base as xs:string) as xs:anyURI?.</summary>
    internal static IXdmIterator FnResolveUri2(DynamicContext ctx, XdmSequence[] args) =>
        Resolve(args[0], args[1].FirstOrNull()?.GetStringValue() ?? string.Empty);

    /// <summary>fn:static-base-uri() as xs:anyURI?.</summary>
    internal static IXdmIterator FnStaticBaseUri(DynamicContext ctx, XdmSequence[] args)
    {
        string? baseUri = ctx.Run.StaticBaseUri;
        return baseUri is null
            ? EmptyIterator.Instance
            : new SingleItemIterator(XdmAtomicValue.AnyUri(baseUri));
    }

    // CA2249 suppressed: string.Contains(char) is not in the netstandard2.0 API surface we write against.
#pragma warning disable CA2249
    private static bool HasHash(string text) => text.IndexOf('#') >= 0;
#pragma warning restore CA2249

    // RFC 3986 §3.1: scheme = ALPHA *( ALPHA / DIGIT / "+" / "-" / "." ) followed by a colon.
    private static bool HasScheme(string reference)
    {
        if (reference.Length < 2 || !((reference[0] >= 'a' && reference[0] <= 'z') || (reference[0] >= 'A' && reference[0] <= 'Z')))
        {
            return false;
        }

        for (int i = 1; i < reference.Length; i++)
        {
            char c = reference[i];
            if (c == ':')
            {
                return true;
            }

            bool schemeChar = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '+' || c == '-' || c == '.';
            if (!schemeChar)
            {
                return false;
            }
        }

        return false;
    }

    internal static IXdmIterator Resolve(XdmSequence relativeArg, string baseUri)
    {
        XdmItem? relativeItem = relativeArg.FirstOrNull();
        if (relativeItem is null)
        {
            return EmptyIterator.Instance;
        }

        string relative = relativeItem.GetStringValue();

        // F&O §8.1: a relative argument that is already an absolute URI is returned as it is, whatever the base is.
        // RFC 3986 §5.2.2: a reference with a scheme is already absolute (.NET will not combine `g:h` with an http base).
        if (relative.IndexOf('#') == relative.LastIndexOf('#') && HasScheme(relative))
        {
            return new SingleItemIterator(XdmAtomicValue.AnyUri(relative));
        }

        // F&O §8.1: the base must be an absolute URI, which has no fragment, and the relative reference at most one "#".
        if (HasHash(baseUri) || !HasScheme(baseUri) || !Uri.TryCreate(baseUri, UriKind.Absolute, out Uri? baseResult))
        {
            throw new XPathDynamicException(
                XPathErrors.FORG0002,
                $"fn:resolve-uri: the base '{baseUri}' is not an absolute URI",
                SourceSpan.None);
        }


        if (relative.IndexOf('#') != relative.LastIndexOf('#') || !Uri.TryCreate(baseResult, relative, out Uri? resolved))
        {
            throw new XPathDynamicException(
                XPathErrors.FORG0002,
                $"fn:resolve-uri: '{relative}' is not a valid URI reference",
                SourceSpan.None);
        }

        return new SingleItemIterator(XdmAtomicValue.AnyUri(resolved.OriginalString));
    }
}
