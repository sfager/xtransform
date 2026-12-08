using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.Xslt;

namespace XTransform;

// What fn:doc and fn:doc-available read for a standalone XPath expression: documents come from the options' resource resolver
// and the same URI gives the same node throughout one evaluation.
internal sealed class XPathDocumentSource : IDocumentSource
{
    private readonly IResourceResolver _resolver;
    private readonly NamePool _pool;
    private readonly Dictionary<string, XdmNode?> _cache = new Dictionary<string, XdmNode?>(StringComparer.Ordinal);

    public XPathDocumentSource(IResourceResolver resolver, NamePool pool, string? defaultBaseUri)
    {
        _resolver = resolver;
        _pool = pool;
        DefaultBaseUri = defaultBaseUri;
    }

    public string? DefaultBaseUri { get; }

    public bool TryGetDocument(string absoluteUri, out XdmNode? document)
    {
        if (!_cache.TryGetValue(absoluteUri, out document))
        {
            document = Load(absoluteUri);
            _cache[absoluteUri] = document;
        }

        return document is not null;
    }

    // No collections: fn:collection raises FODC0002 / FODC0004.
    public bool TryGetCollection(string? absoluteUri, out IReadOnlyList<XdmNode>? nodes)
    {
        nodes = null;
        return false;
    }

    private XdmNode? Load(string absoluteUri)
    {
        if (!Uri.TryCreate(absoluteUri, UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        using Stream? stream = _resolver.Open(uri);
        if (stream is null)
        {
            return null;
        }

        try
        {
            using XmlReader reader = XsltInput.CreateReader(stream, absoluteUri);
            return XsltInput.Load(reader, _pool);
        }
        catch (XmlException)
        {
            // fn:doc-available is false and fn:doc raises FODC0002 for a document that is not well-formed (F&O 14.8).
            return null;
        }
    }
}
