// XSLT 2.0 and XQuery 1.0 Serialization §6 and §7 — the parts of the html and xhtml output methods that change the event stream
// rather than the way it is written: the <meta http-equiv="Content-Type"> element (include-content-type), the escaping of URI
// attributes (escape-uri-attributes) and Unicode normalization (normalization-form). The filter sits between the SequenceNormalizer
// and the emitter that writes the text.

using System;
using System.Collections.Generic;
using System.Text;
using XTransform.Xdm;

namespace XTransform.Serialization;

/// <summary>Parameters of <see cref="HtmlOutputFilter"/>.</summary>
internal sealed class HtmlFilterOptions
{
    /// <summary>True for method="xhtml" (elements in the XHTML namespace), false for method="html".</summary>
    public bool Xhtml { get; init; }

    /// <summary>html-version 5: XHTML-namespace elements count as HTML elements in the html method.</summary>
    public bool Html5 { get; init; }

    /// <summary><c>include-content-type</c> (default yes).</summary>
    public bool IncludeContentType { get; init; } = true;

    /// <summary><c>media-type</c> written into the <c>meta</c> element.</summary>
    public string MediaType { get; init; } = "text/html";

    /// <summary>The name of the output encoding as it is written into the <c>meta</c> element.</summary>
    public string CharsetName { get; init; } = "UTF-8";

    /// <summary><c>escape-uri-attributes</c> (default yes).</summary>
    public bool EscapeUriAttributes { get; init; } = true;

    /// <summary><c>normalization-form</c>: null for none.</summary>
    public NormalizationForm? Normalization { get; init; }
}

/// <summary>An <see cref="IResultReceiver"/> that adjusts the events of an HTML or XHTML result before they are written.</summary>
internal sealed class HtmlOutputFilter : IResultReceiver, IDisposable
{
    private readonly IResultReceiver _inner;
    private readonly NamePool _pool;
    private readonly HtmlFilterOptions _options;
    private readonly Stack<bool> _isHead = new Stack<bool>();

    // The start of an element is held until its attributes are known: the meta element that an existing one replaces is recognised by
    // an attribute, and the URI attributes are recognised by the element name.
    private bool _hasPending;
    private int _pendingName;
    private SourceSpan _pendingLocation;
    private readonly List<string> _pendingPrefixes = new List<string>();
    private readonly List<string> _pendingUris = new List<string>();
    private readonly List<int> _pendingAttributeNames = new List<int>();
    private readonly List<string> _pendingAttributeValues = new List<string>();

    // Greater than zero while inside a meta element that the inserted one replaces.
    private int _suppress;

    /// <summary>Initializes a filter that passes its events to <paramref name="inner"/>.</summary>
    public HtmlOutputFilter(IResultReceiver inner, NamePool pool, HtmlFilterOptions options)
    {
        _inner = inner;
        _pool = pool;
        _options = options;
    }

    /// <inheritdoc/>
    public void StartDocument() => _inner.StartDocument();

    /// <inheritdoc/>
    public void EndDocument()
    {
        FlushPending();
        _inner.EndDocument();
    }

    /// <inheritdoc/>
    public void StartElement(int nameCode, SourceSpan location)
    {
        FlushPending();
        if (_suppress > 0)
        {
            _suppress++;
            return;
        }

        _hasPending = true;
        _pendingName = nameCode;
        _pendingLocation = location;
    }

    /// <inheritdoc/>
    public void Namespace(string prefix, string uri)
    {
        if (_hasPending)
        {
            _pendingPrefixes.Add(prefix);
            _pendingUris.Add(uri);
        }
    }

    /// <inheritdoc/>
    public void Attribute(int nameCode, string value, SourceSpan location)
    {
        if (_hasPending)
        {
            _pendingAttributeNames.Add(nameCode);
            _pendingAttributeValues.Add(value);
        }
    }

    /// <inheritdoc/>
    public void EndElement()
    {
        FlushPending();
        if (_suppress > 0)
        {
            _suppress--;
            return;
        }

        if (_isHead.Count > 0)
        {
            _isHead.Pop();
        }

        _inner.EndElement();
    }

    /// <inheritdoc/>
    public void Text(string text)
    {
        FlushPending();
        if (_suppress == 0)
        {
            _inner.Text(Normalize(text));
        }
    }

    /// <inheritdoc/>
    public void Comment(string text)
    {
        FlushPending();
        if (_suppress == 0)
        {
            _inner.Comment(Normalize(text));
        }
    }

    /// <inheritdoc/>
    public void ProcessingInstruction(string target, string data)
    {
        FlushPending();
        if (_suppress == 0)
        {
            _inner.ProcessingInstruction(target, Normalize(data));
        }
    }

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
    public void Dispose()
    {
        FlushPending();
        (_inner as IDisposable)?.Dispose();
    }

    // ── Held start tag ─────────────────────────────────────────────────────

    private void FlushPending()
    {
        if (!_hasPending)
        {
            return;
        }

        _hasPending = false;
        QName element = _pool.GetQName(_pendingName);
        bool isHtml = IsHtmlElement(element);

        // A meta element that already sets the content type is replaced by the one this filter inserts (Serialization 2.0 §7.1).
        if (_options.IncludeContentType && isHtml && _isHead.Count > 0 && _isHead.Peek() && IsName(element, "meta") && SetsContentType())
        {
            _suppress = 1;
            ClearPending();
            return;
        }

        _inner.StartElement(_pendingName, _pendingLocation);
        for (int i = 0; i < _pendingPrefixes.Count; i++)
        {
            _inner.Namespace(_pendingPrefixes[i], _pendingUris[i]);
        }

        for (int i = 0; i < _pendingAttributeNames.Count; i++)
        {
            QName attribute = _pool.GetQName(_pendingAttributeNames[i]);
            string value = Normalize(_pendingAttributeValues[i]);
            if (_options.EscapeUriAttributes
                && isHtml
                && attribute.NamespaceUri.Length == 0
                && HtmlNames.IsUriAttribute(element.LocalName, attribute.LocalName))
            {
                value = EscapeHtmlUri(value);
            }

            _inner.Attribute(_pendingAttributeNames[i], value, SourceSpan.None);
        }

        bool head = isHtml && IsName(element, "head");
        _isHead.Push(head);
        ClearPending();

        // The meta element is the first child of head (Serialization 2.0 §7.1).
        if (head && _options.IncludeContentType)
        {
            QName meta = new QName(element.Prefix, element.NamespaceUri, "meta");
            _inner.StartElement(_pool.Allocate(meta), SourceSpan.None);
            _inner.Attribute(_pool.Allocate(new QName("http-equiv")), "Content-Type", SourceSpan.None);
            _inner.Attribute(_pool.Allocate(new QName("content")), _options.MediaType + "; charset=" + _options.CharsetName, SourceSpan.None);
            _inner.EndElement();
        }
    }

    private void ClearPending()
    {
        _pendingPrefixes.Clear();
        _pendingUris.Clear();
        _pendingAttributeNames.Clear();
        _pendingAttributeValues.Clear();
    }

    private bool SetsContentType()
    {
        for (int i = 0; i < _pendingAttributeNames.Count; i++)
        {
            QName attribute = _pool.GetQName(_pendingAttributeNames[i]);
            if (attribute.NamespaceUri.Length == 0
                && string.Equals(attribute.LocalName, "http-equiv", StringComparison.OrdinalIgnoreCase)
                && string.Equals(_pendingAttributeValues[i].Trim(), "content-type", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // ── Classification ─────────────────────────────────────────────────────

    // Serialization 2.0 §6: the xhtml method treats the elements in the XHTML namespace specially; §7: the html method treats the
    // elements in no namespace (and, for HTML 5, in the XHTML namespace) as HTML elements.
    private bool IsHtmlElement(QName element) => IsHtmlElement(_options, element);

    /// <summary>True when <paramref name="element"/> is an HTML element for the method the options name.</summary>
    internal static bool IsHtmlElement(HtmlFilterOptions options, QName element)
    {
        bool xhtmlNamespace = string.Equals(element.NamespaceUri, HtmlNames.XhtmlNamespace, StringComparison.Ordinal);
        return options.Xhtml
            ? xhtmlNamespace
            : element.NamespaceUri.Length == 0 || (options.Html5 && xhtmlNamespace);
    }

    // The html method compares names without regard to case; the xhtml method, which is XML, does not.
    private bool IsName(QName element, string name) =>
        string.Equals(element.LocalName, name, _options.Xhtml ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    // ── Text transformations ───────────────────────────────────────────────

    private string Normalize(string text) =>
        _options.Normalization is NormalizationForm form && text.Length > 0 ? text.Normalize(form) : text;

    // fn:escape-html-uri: every character outside #x20-#x7E is written as the %HH escapes of its UTF-8 encoding.
    internal static string EscapeHtmlUri(string value)
    {
        // The URI is put into Unicode normalization form C first (Serialization 2.0 §7.2).
        try
        {
            value = value.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // A lone surrogate cannot be normalized; it is escaped as it is.
        }

        StringBuilder? sb = null;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c >= ' ' && c <= '~')
            {
                sb?.Append(c);
                continue;
            }

            if (sb is null)
            {
                sb = new StringBuilder(value.Length + 8);
                sb.Append(value, 0, i);
            }

            string piece;
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                piece = value.Substring(i, 2);
                i++;
            }
            else
            {
                piece = c.ToString();
            }

            foreach (byte b in Encoding.UTF8.GetBytes(piece))
            {
                sb.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        return sb is null ? value : sb.ToString();
    }
}
