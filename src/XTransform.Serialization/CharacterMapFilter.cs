// XSLT 2.0 §20.1 and Serialization 2.0 §10 — character maps. Each character of a text node or an attribute value that the map names
// is replaced by the string the map gives, which is written without escaping. Comments, processing instructions, names and the text
// of a cdata-section-elements element are left as they are. The replacement travels through the emitter as a raw span.

using System;
using System.Collections.Generic;
using System.Text;
using XTransform.Xdm;

namespace XTransform.Serialization;

/// <summary>An <see cref="IResultReceiver"/> that applies a character map to the text and attribute values it passes on.</summary>
internal sealed class CharacterMapFilter : IResultReceiver, IDisposable
{
    private readonly IResultReceiver _inner;
    private readonly NamePool _pool;
    private readonly IReadOnlyDictionary<int, string> _map;
    private readonly HashSet<QName>? _cdata;
    private readonly Stack<bool> _inCdata = new Stack<bool>();
    private readonly HtmlFilterOptions? _html;
    private QName _element;

    /// <summary>Initializes a filter that passes its events to <paramref name="inner"/>.</summary>
    public CharacterMapFilter(IResultReceiver inner, NamePool pool, IReadOnlyDictionary<int, string> map, IReadOnlyCollection<QName>? cdataSectionElements, HtmlFilterOptions? html = null)
    {
        _inner = inner;
        _pool = pool;
        _map = map;
        _cdata = cdataSectionElements is { Count: > 0 } ? new HashSet<QName>(cdataSectionElements) : null;
        _html = html;
    }

    /// <inheritdoc/>
    public void StartDocument() => _inner.StartDocument();

    /// <inheritdoc/>
    public void EndDocument() => _inner.EndDocument();

    /// <inheritdoc/>
    public void StartElement(int nameCode, SourceSpan location)
    {
        _element = _pool.GetQName(nameCode);
        _inCdata.Push(_cdata is not null && _cdata.Contains(_element));
        _inner.StartElement(nameCode, location);
    }

    /// <inheritdoc/>
    public void Namespace(string prefix, string uri) => _inner.Namespace(prefix, uri);

    /// <inheritdoc/>
    public void Attribute(int nameCode, string value, SourceSpan location) =>
        _inner.Attribute(nameCode, IsEscapedUriAttribute(nameCode) ? value : Map(value), location);

    /// <inheritdoc/>
    public void EndElement()
    {
        if (_inCdata.Count > 0)
        {
            _inCdata.Pop();
        }

        _inner.EndElement();
    }

    /// <inheritdoc/>
    public void Text(string text) => _inner.Text(_inCdata.Count > 0 && _inCdata.Peek() ? text : Map(text));

    /// <inheritdoc/>
    public void Comment(string text) => _inner.Comment(text);

    /// <inheritdoc/>
    public void ProcessingInstruction(string target, string data) => _inner.ProcessingInstruction(target, data);

    /// <inheritdoc/>
    public void Append(XdmItem item)
    {
        switch (item)
        {
            case XdmAtomicValue atomic:
                Text(atomic.GetStringValue());
                return;

            case XdmNode node when node.NodeKind == XdmNodeKind.Attribute && node.NodeName is QName attrName:
                Attribute(_pool.Allocate(attrName), node.GetStringValue(), SourceSpan.None);
                return;

            case XdmNode node when node.NodeKind == XdmNodeKind.Namespace && node.NodeName is QName nsName:
                Namespace(nsName.LocalName, node.GetStringValue());
                return;

            case XdmNode node:
                TinyTreeEmitter.EmitSubtree(node.Handle.Tree, node.Handle.Index, this);
                return;
        }
    }

    /// <summary>Disposes the inner receiver.</summary>
    public void Dispose() => (_inner as IDisposable)?.Dispose();

    // A URI attribute that the html and xhtml methods escape is not character-mapped (Serialization 2.0 §7.2).
    private bool IsEscapedUriAttribute(int nameCode)
    {
        if (_html is null || !_html.EscapeUriAttributes || !HtmlOutputFilter.IsHtmlElement(_html, _element))
        {
            return false;
        }

        QName attribute = _pool.GetQName(nameCode);
        return attribute.NamespaceUri.Length == 0 && HtmlNames.IsUriAttribute(_element.LocalName, attribute.LocalName);
    }

    // Replaces each mapped character by its raw span; a value with no mapped character is returned as it is.
    private string Map(string value)
    {
        StringBuilder? sb = null;
        for (int i = 0; i < value.Length; i++)
        {
            int length = char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) ? 2 : 1;
            int codePoint = length == 2 ? char.ConvertToUtf32(value[i], value[i + 1]) : value[i];
            if (_map.TryGetValue(codePoint, out string? replacement))
            {
                if (sb is null)
                {
                    sb = new StringBuilder(value.Length + 16);
                    sb.Append(value, 0, i);
                }

                sb.Append(RawSpan.Encode(replacement));
            }
            else
            {
                sb?.Append(value, i, length);
            }

            i += length - 1;
        }

        return sb is null ? value : sb.ToString();
    }
}
