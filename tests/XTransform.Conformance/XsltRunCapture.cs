// What a conformance run delivered besides the principal result: xsl:message output and secondary result documents.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XTransform.Xdm;

namespace XTransform.Conformance;

/// <summary>Collects messages and result documents; also the <see cref="IResultDocumentHandler"/> of the run.</summary>
internal sealed class XsltRunCapture : IResultDocumentHandler
{
    private readonly Dictionary<string, MemoryStream> _documents = new Dictionary<string, MemoryStream>(StringComparer.Ordinal);

    /// <summary>The base output URI of every run; assertions name result documents relative to it.</summary>
    public static Uri BaseOutputUri { get; } = new Uri(Path.Combine(Path.GetTempPath(), "xtransform-conformance", "principal.out"));

    /// <summary>The messages in the order they were raised.</summary>
    public List<XsltMessage> Messages { get; } = new List<XsltMessage>();

    /// <inheritdoc/>
    public Stream Open(Uri href)
    {
        MemoryStream stream = new MemoryStream();
        _documents[href.AbsoluteUri] = stream;
        return stream;
    }

    /// <inheritdoc/>
    public void Close(Uri href, Stream stream)
    {
    }

    /// <summary>The text of the result document written to <paramref name="relativeUri"/>, or null when there is none.</summary>
    public string? DocumentText(string relativeUri)
    {
        string key = new Uri(BaseOutputUri, relativeUri).AbsoluteUri;
        return _documents.TryGetValue(key, out MemoryStream? stream) ? new UTF8Encoding(false).GetString(stream.ToArray()) : null;
    }

    /// <summary>The message content serialized as XML (without a declaration).</summary>
    public static string Serialize(XsltMessage message)
    {
        using MemoryStream stream = new MemoryStream();
        // The names in the message's tree are codes of the pool the run allocated them from.
        NamePool pool = message.Content.Count > 0 && message.Content[0] is XdmNode { Handle.Tree: { } tree } ? tree.NamePool : new NamePool();
        using (XTransform.Serialization.XmlEmitter emitter = XTransform.Serialization.XmlEmitter.Create(
                   stream,
                   pool,
                   new XTransform.Serialization.XmlEmitterOptions { OmitXmlDeclaration = true }))
        {
            foreach (XdmItem item in message.Content)
            {
                emitter.Append(item);
            }
        }

        return new UTF8Encoding(false).GetString(stream.ToArray());
    }
}
