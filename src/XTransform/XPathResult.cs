using System;
using System.Collections;
using System.Collections.Generic;

namespace XTransform;

/// <summary>The materialised result sequence of an XPath evaluation, in the order the expression returned it.</summary>
public sealed class XPathResult : IReadOnlyList<XPathResultItem>
{
    private readonly XPathResultItem[] _items;

    internal XPathResult(XPathResultItem[] items, TimeSpan elapsed)
    {
        _items = items;
        Elapsed = elapsed;
    }

    /// <summary>How long evaluation took, not counting loading of the source document.</summary>
    public TimeSpan Elapsed { get; }

    /// <inheritdoc/>
    public int Count => _items.Length;

    /// <inheritdoc/>
    public XPathResultItem this[int index] => _items[index];

    /// <inheritdoc/>
    public IEnumerator<XPathResultItem> GetEnumerator() => ((IEnumerable<XPathResultItem>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
