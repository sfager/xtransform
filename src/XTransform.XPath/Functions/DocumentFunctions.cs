// F&O section 14 - Functions on documents and collections: fn:doc, fn:doc-available, fn:collection.

using System;
using System.Collections.Generic;
using XTransform.Xdm;
using XTransform.Xdm.Iterators;

namespace XTransform.XPath.Functions;

/// <summary>
/// The standalone XPath versions of fn:doc, fn:doc-available and fn:collection. They read through the host's
/// <see cref="IDocumentSource"/> on the <see cref="RunState"/>; XSLT supplies its own versions of fn:doc and
/// fn:doc-available, which take precedence there.
/// </summary>
internal static class DocumentFunctions
{
    // F&O section 14.8 - fn:doc($uri as xs:string?) as document-node()?
    /// <summary>Implements fn:doc.</summary>
    internal static IXdmIterator FnDoc(DynamicContext ctx, XdmSequence[] args)
    {
        XdmItem? arg = args[0].FirstOrNull();
        if (arg is null)
        {
            return EmptyIterator.Instance;
        }

        string absolute = ResolveDocumentUri(ctx, ((XdmAtomicValue)arg).GetStringValue(), XPathErrors.FODC0005);
        if (ctx.Run.Documents is { } source && source.TryGetDocument(absolute, out XdmNode? document) && document is not null)
        {
            return new SingleItemIterator(document);
        }

        throw new XPathDynamicException(XPathErrors.FODC0002, $"The document '{absolute}' cannot be retrieved.", default);
    }

    // F&O section 14.9 - fn:doc-available($uri as xs:string?) as xs:boolean
    /// <summary>Implements fn:doc-available.</summary>
    internal static IXdmIterator FnDocAvailable(DynamicContext ctx, XdmSequence[] args)
    {
        XdmItem? arg = args[0].FirstOrNull();
        if (arg is null)
        {
            return new SingleItemIterator(XdmAtomicValue.Boolean(false));
        }

        string absolute = ResolveDocumentUri(ctx, ((XdmAtomicValue)arg).GetStringValue(), XPathErrors.FODC0005);
        bool available = ctx.Run.Documents is { } source && source.TryGetDocument(absolute, out XdmNode? document) && document is not null;
        return new SingleItemIterator(XdmAtomicValue.Boolean(available));
    }

    // F&O section 14.10 - fn:collection() as node()*
    /// <summary>Implements the 0-argument fn:collection: the default collection.</summary>
    internal static IXdmIterator FnCollection0(DynamicContext ctx, XdmSequence[] args)
    {
        return CollectionOf(ctx, null);
    }

    // F&O section 14.10 - fn:collection($arg as xs:string?) as node()*
    /// <summary>Implements the 1-argument fn:collection; an empty argument is the default collection.</summary>
    internal static IXdmIterator FnCollection1(DynamicContext ctx, XdmSequence[] args)
    {
        XdmItem? arg = args[0].FirstOrNull();
        if (arg is null)
        {
            return CollectionOf(ctx, null);
        }

        // An invalid URI is FODC0004 here (not FODC0005)
        string absolute = ResolveDocumentUri(ctx, ((XdmAtomicValue)arg).GetStringValue(), XPathErrors.FODC0004);
        return CollectionOf(ctx, absolute);
    }

    private static IXdmIterator CollectionOf(DynamicContext ctx, string? absoluteUri)
    {
        if (ctx.Run.Documents is { } source && source.TryGetCollection(absoluteUri, out IReadOnlyList<XdmNode>? nodes) && nodes is not null)
        {
            XdmItem[] items = new XdmItem[nodes.Count];
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = nodes[i];
            }

            return items.Length == 0 ? EmptyIterator.Instance : new ArrayIterator(items);
        }

        // F&O section 14.10: a collection that cannot be retrieved, the default one included, is FODC0002 (FODC0004 is for an invalid URI)
        throw new XPathDynamicException(
            XPathErrors.FODC0002,
            absoluteUri is null ? "There is no default collection." : $"The collection '{absoluteUri}' is not available.",
            default);
    }

    // A URI reference resolved against the static base URI. The reference must be a valid xs:anyURI (no bad percent-escape, no
    // leading colon); a relative one needs a static base URI. <paramref name="invalid"/> is the error code for either failure.
    private static string ResolveDocumentUri(DynamicContext ctx, string reference, QName invalid)
    {
        if (!XdmAtomicValue.TryParse(reference, XdmTypeCode.AnyUri, out _))
        {
            throw new XPathDynamicException(invalid, $"'{reference}' is not a valid URI reference.", default);
        }

        if (Uri.TryCreate(reference, UriKind.Absolute, out Uri? absolute) && !string.IsNullOrEmpty(absolute.Scheme) && reference.IndexOf(':') > 1)
        {
            return RemoveFragment(absolute);
        }

        string? baseUri = ctx.Run.StaticBaseUri;
        if (string.IsNullOrEmpty(baseUri))
        {
            baseUri = ctx.Run.Documents?.DefaultBaseUri;
        }
        if (string.IsNullOrEmpty(baseUri) || !Uri.TryCreate(baseUri, UriKind.Absolute, out Uri? baseAbsolute))
        {
            // A relative reference with nothing to resolve it against cannot be retrieved (FODC0002), it is not an invalid URI.
            throw new XPathDynamicException(XPathErrors.FODC0002, $"'{reference}' is relative and there is no static base URI.", default);
        }

        if (!Uri.TryCreate(baseAbsolute, reference, out Uri? resolved))
        {
            throw new XPathDynamicException(XPathErrors.FODC0002, $"'{reference}' cannot be resolved against '{baseUri}'.", default);
        }

        return RemoveFragment(resolved);
    }

    // A fragment does not select anything for fn:doc: the document is the one the URI without it names.
    private static string RemoveFragment(Uri uri)
    {
        return uri.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.Fragment, UriFormat.UriEscaped);
    }
}
