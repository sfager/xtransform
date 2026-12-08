using System;
using System.Collections.Generic;

namespace XTransform;

/// <summary>Static-context settings for <see cref="XPathExpression"/>.</summary>
public sealed class XPathEvaluatorOptions
{
    /// <summary>Prefix to namespace URI bindings of the static context; the <c>xml</c> prefix is always bound.</summary>
    public IReadOnlyDictionary<string, string>? Namespaces { get; init; }

    /// <summary>The default element and type namespace of the static context; no namespace when <see langword="null"/>.</summary>
    public string? DefaultElementNamespace { get; init; }

    /// <summary>The static base URI (what <c>fn:static-base-uri</c> returns and <c>fn:doc</c> resolves against); undefined when <see langword="null"/>.</summary>
    public Uri? BaseUri { get; init; }

    /// <summary>Opens the documents that <c>fn:doc</c> reads. Default: the local file system, no network access.</summary>
    public IResourceResolver? ResourceResolver { get; init; }

    /// <summary>
    /// When true, a document loaded through <see cref="XPathExpression.LoadDocument"/> records the line and column of each node so
    /// that results can be located in the source text (<see cref="XPathResultItem.Line"/>); costs two integers per node and attribute.
    /// </summary>
    public bool RecordSourcePositions { get; init; }
}
