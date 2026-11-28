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
    private XsltOutputSettings _settings;

    /// <summary>Initializes a receiver that builds its target with <paramref name="create"/>, starting from <paramref name="settings"/>.</summary>
    public DeferredPrincipalReceiver(Func<XsltOutputSettings, IResultReceiver> create, XsltOutputSettings settings)
    {
        _create = create;
        _settings = settings;
    }

    /// <summary>Replaces the serialization parameters; false (and no change) once the target exists.</summary>
    public bool TryChangeSettings(XsltOutputSettings settings)
    {
        if (_inner is not null)
        {
            return false;
        }

        _settings = settings;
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
    public void StartElement(int nameCode, SourceSpan location) => Inner.StartElement(nameCode, location);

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
