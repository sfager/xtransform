using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using XTransform.Xdm;

namespace XTransform.Ide.Services;

/// <summary>The default <see cref="IXPathService"/>, on <see cref="XPathExpression"/>.</summary>
internal sealed class XPathService : IXPathService
{
    /// <inheritdoc />
    public Task<XPathQueryResult> EvaluateAsync(XPathRequest request, CancellationToken cancellationToken) =>
        Task.Run(() => Evaluate(request, cancellationToken), CancellationToken.None);

    /// <inheritdoc />
    public IReadOnlyList<NamespaceBinding> ReadRootNamespaces(string sourceText)
    {
        List<NamespaceBinding> bindings = new List<NamespaceBinding>();
        try
        {
            using StringReader text = new StringReader(sourceText);
            using XmlReader reader = XmlReader.Create(text, SourceSettings(), (string?)null);
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                if (reader.MoveToFirstAttribute())
                {
                    do
                    {
                        if (reader.Prefix == "xmlns")
                        {
                            bindings.Add(new NamespaceBinding(reader.LocalName, reader.Value));
                        }
                        else if (reader.Prefix.Length == 0 && reader.LocalName == "xmlns")
                        {
                            bindings.Insert(0, new NamespaceBinding(string.Empty, reader.Value));
                        }
                    }
                    while (reader.MoveToNextAttribute());
                }

                break;
            }
        }
        catch (XmlException)
        {
            // Not well-formed: whatever was found before the problem is still useful, and the editor already reports the error.
        }

        return bindings;
    }

    private static XPathQueryResult Evaluate(XPathRequest request, CancellationToken cancellationToken)
    {
        Dictionary<string, string> prefixes = new Dictionary<string, string>(StringComparer.Ordinal);
        string? defaultNamespace = null;
        foreach (NamespaceBinding binding in request.Namespaces)
        {
            if (binding.Prefix.Length == 0)
            {
                defaultNamespace = binding.Uri;
            }
            else
            {
                prefixes[binding.Prefix] = binding.Uri;
            }
        }

        Uri? baseUri = request.SourcePath is not null && Uri.TryCreate(request.SourcePath, UriKind.Absolute, out Uri? uri) ? uri : null;
        XPathEvaluatorOptions options = new XPathEvaluatorOptions
        {
            Namespaces = prefixes,
            DefaultElementNamespace = defaultNamespace,
            BaseUri = baseUri,
            RecordSourcePositions = true,
        };

        try
        {
            XPathExpression expression = XPathExpression.Compile(request.Expression, options);
            using StringReader text = new StringReader(request.SourceText);
            using XmlReader reader = XmlReader.Create(text, SourceSettings(), request.SourcePath);
            XPathResult result = expression.Evaluate(reader, cancellationToken);

            List<XPathItem> items = new List<XPathItem>(result.Count);
            for (int i = 0; i < result.Count; i++)
            {
                XPathResultItem item = result[i];
                items.Add(new XPathItem(
                    i + 1,
                    item.Kind == XPathItemKind.Atomic ? item.TypeName : KindName(item.Kind),
                    item.StringValue,
                    item.Xml,
                    item.Line ?? 0,
                    item.Column ?? 0));
            }

            return new XPathQueryResult(items, null, false, result.Elapsed);
        }
        catch (OperationCanceledException)
        {
            return new XPathQueryResult(Array.Empty<XPathItem>(), null, true, TimeSpan.Zero);
        }
        catch (XmlException ex)
        {
            return Failed(new XPathError(string.Empty, ex.Message, false, -1, 0, true, ex.LineNumber, ex.LinePosition));
        }
        catch (XPathStaticException ex)
        {
            return Failed(new XPathError(ex.ErrorCode.LocalName, ex.Message, true, ex.Location.Start, ex.Location.Length, false, 0, 0));
        }
        catch (XTransformException ex)
        {
            return Failed(new XPathError(ex.ErrorCode.LocalName, ex.Message, false, -1, 0, false, 0, 0));
        }
    }

    private static XPathQueryResult Failed(XPathError error) =>
        new XPathQueryResult(Array.Empty<XPathItem>(), error, false, TimeSpan.Zero);

    private static string KindName(XPathItemKind kind) => kind switch
    {
        XPathItemKind.ProcessingInstruction => "processing-instruction",
        _ => kind.ToString().ToLower(CultureInfo.InvariantCulture),
    };

    // The same settings as the transformation and the editor's checker: the internal DTD subset is read, nothing external, entity expansion capped.
    private static XmlReaderSettings SourceSettings() => new XmlReaderSettings
    {
        DtdProcessing = DtdProcessing.Parse,
        XmlResolver = null,
        MaxCharactersFromEntities = 10_000_000,
    };
}
