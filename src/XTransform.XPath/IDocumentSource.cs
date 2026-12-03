// The documents a run can reach by URI: what fn:doc, fn:doc-available and fn:collection read (F&O sections 14.8 to 14.10).

using System.Collections.Generic;
using XTransform.Xdm;

namespace XTransform.XPath;

/// <summary>
/// The host's answer to "which document is at this URI?" and "which nodes are in this collection?". The XPath library has no way
/// of its own to read a resource; a host (the QT3 harness, for one) attaches an implementation to <see cref="RunState.Documents"/>.
/// XSLT does not use it: its own <c>doc</c> and <c>doc-available</c> read through the stylesheet's resource resolver.
/// </summary>
internal interface IDocumentSource
{
    /// <summary>The absolute URI relative references are resolved against when the static context has no base URI, or null.</summary>
    public string? DefaultBaseUri { get; }

    /// <summary>
    /// Gets the document node at <paramref name="absoluteUri"/>. The same node is returned for the same URI during a run, so that
    /// <c>doc($u) is doc($u)</c> holds (F&amp;O section 14.8: the function is stable).
    /// </summary>
    /// <param name="absoluteUri">An absolute URI.</param>
    /// <param name="document">The document node, when the result is true.</param>
    /// <returns>False when no document can be retrieved (FODC0002 for fn:doc, false for fn:doc-available).</returns>
    public bool TryGetDocument(string absoluteUri, out XdmNode? document);

    /// <summary>Gets the nodes of a collection.</summary>
    /// <param name="absoluteUri">The URI of the collection, or null for the default collection.</param>
    /// <param name="nodes">The nodes, when the result is true.</param>
    /// <returns>False when there is no such collection (FODC0002 for the default one, FODC0004 for a named one).</returns>
    public bool TryGetCollection(string? absoluteUri, out IReadOnlyList<XdmNode>? nodes);
}
