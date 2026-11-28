// Serialization 2.0 §4 — normalization-form for the xml and text methods: the text, attribute values, comments and processing
// instructions are put into the requested Unicode normalization form before they are written. (The html and xhtml methods do
// this in HtmlOutputFilter.)

using System;
using System.Text;
using XTransform.Xdm;

namespace XTransform.Serialization;

/// <summary>An <see cref="IResultReceiver"/> that normalizes the strings it passes on.</summary>
internal sealed class NormalizationFilter : IResultReceiver, IDisposable
{
    private readonly IResultReceiver _inner;
    private readonly NamePool _pool;
    private readonly NormalizationForm _form;

    /// <summary>Initializes a filter that passes its events to <paramref name="inner"/>.</summary>
    public NormalizationFilter(IResultReceiver inner, NamePool pool, NormalizationForm form)
    {
        _inner = inner;
        _pool = pool;
        _form = form;
    }

    /// <inheritdoc/>
    public void StartDocument() => _inner.StartDocument();

    /// <inheritdoc/>
    public void EndDocument() => _inner.EndDocument();

    /// <inheritdoc/>
    public void StartElement(int nameCode, SourceSpan location) => _inner.StartElement(nameCode, location);

    /// <inheritdoc/>
    public void Namespace(string prefix, string uri) => _inner.Namespace(prefix, uri);

    /// <inheritdoc/>
    public void Attribute(int nameCode, string value, SourceSpan location) => _inner.Attribute(nameCode, Normalize(value), location);

    /// <inheritdoc/>
    public void EndElement() => _inner.EndElement();

    /// <inheritdoc/>
    public void Text(string text) => _inner.Text(Normalize(text));

    /// <inheritdoc/>
    public void Comment(string text) => _inner.Comment(Normalize(text));

    /// <inheritdoc/>
    public void ProcessingInstruction(string target, string data) => _inner.ProcessingInstruction(target, Normalize(data));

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

    // Raw spans (character-map replacements, disable-output-escaping text) are not normalized: only the text between them is.
    private string Normalize(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        if (text.IndexOf(RawSpan.Start) < 0)
        {
            return text.Normalize(_form);
        }

        StringBuilder sb = new StringBuilder(text.Length);
        int position = 0;
        while (position < text.Length)
        {
            int start = text.IndexOf(RawSpan.Start, position);
            if (start < 0)
            {
                sb.Append(text.Substring(position).Normalize(_form));
                break;
            }

            sb.Append(text.Substring(position, start - position).Normalize(_form));
            int end = text.IndexOf(RawSpan.End, start);
            int stop = end < 0 ? text.Length : end + 1;
            sb.Append(text, start, stop - start);
            position = stop;
        }

        return sb.ToString();
    }
}
