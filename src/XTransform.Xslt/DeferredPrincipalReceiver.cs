// The principal result's receiver, created when the first content arrives. Until then an xsl:result-document without an href can still
// replace the serialization parameters (XSLT 2.0 §19.1), which the emitter fixes when it is created.

using System;
using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>Forwards to a receiver that is built, from the settings in force, on the first event after the document starts.</summary>
internal sealed class DeferredPrincipalReceiver : IResultReceiver, IBaseUriReceiver, IDisposable
{
    private readonly Func<XsltOutputSettings, IResultReceiver> _create;
    private IResultReceiver? _inner;
    private int _pendingStarts;
    private readonly NamePool? _pool;
    private bool _xhtmlDefault;
    private XsltOutputSettings _settings;

    /// <summary>
    /// Initializes a receiver that builds its target with <paramref name="create"/>, starting from <paramref name="settings"/>. With a
    /// <paramref name="pool"/>, a declaration without a method gives an HTML result when the root element is <c>html</c> in no namespace.
    /// </summary>
    public DeferredPrincipalReceiver(Func<XsltOutputSettings, IResultReceiver> create, XsltOutputSettings settings, NamePool? pool = null, bool xhtmlDefault = true)
    {
        _create = create;
        _settings = settings;
        _pool = pool;
        _xhtmlDefault = xhtmlDefault;
    }

    /// <summary>Replaces the serialization parameters; false (and no change) once the target exists.</summary>
    public bool TryChangeSettings(XsltOutputSettings settings)
    {
        if (_inner is not null)
        {
            return false;
        }

        _settings = settings;

        // XSLT 2.0 §20.1: only a result tree generated implicitly keeps XML as the default in a version 1.0 stylesheet.
        _xhtmlDefault = true;
        return true;
    }

    private IResultReceiver Inner
    {
        get
        {
            if (_inner is null)
            {
                _inner = _create(_settings);
                for (; _pendingStarts > 0; _pendingStarts--)
                {
                    _inner.StartDocument();
                }
            }

            return _inner;
        }
    }

    /// <inheritdoc/>
    public void StartDocument()
    {
        if (_inner is null)
        {
            _pendingStarts++;
        }
        else
        {
            _inner.StartDocument();
        }
    }

    /// <inheritdoc/>
    public void EndDocument() => Inner.EndDocument();

    /// <inheritdoc/>
    public void StartElement(int nameCode, SourceSpan location)
    {
        // XSLT 2.0 §20.1: with no method, the root element html (in any case) in no namespace selects the html method, and html (in
        // lower case) in the XHTML namespace selects the xhtml method.
        if (_inner is null && _pool is not null && _settings.MethodDefaulted)
        {
            QName root = _pool.GetQName(nameCode);
            if (root.NamespaceUri.Length == 0 && string.Equals(root.LocalName, "html", StringComparison.OrdinalIgnoreCase))
            {
                _settings = _settings.WithMethod("html");
            }
            else if (_xhtmlDefault && root.NamespaceUri == "http://www.w3.org/1999/xhtml" && root.LocalName == "html")
            {
                _settings = _settings.WithMethod("xhtml");
            }
        }

        Inner.StartElement(nameCode, location);
    }

    /// <inheritdoc/>
    public void Namespace(string prefix, string uri) => Inner.Namespace(prefix, uri);

    /// <inheritdoc/>
    public void Attribute(int nameCode, string value, SourceSpan location) => Inner.Attribute(nameCode, value, location);

    /// <inheritdoc/>
    public void EndElement() => Inner.EndElement();

    /// <inheritdoc/>
    public void Text(string text) => Inner.Text(text);

    /// <inheritdoc/>
    public void Comment(string text) => Inner.Comment(text);

    /// <inheritdoc/>
    public void ProcessingInstruction(string target, string data) => Inner.ProcessingInstruction(target, data);

    /// <inheritdoc/>
    public void Append(XdmItem item) => Inner.Append(item);

    /// <inheritdoc/>
    public void BaseUri(string baseUri) => (Inner as IBaseUriReceiver)?.BaseUri(baseUri);

    /// <inheritdoc/>
    public void Dispose() => (_inner as IDisposable)?.Dispose();
}
