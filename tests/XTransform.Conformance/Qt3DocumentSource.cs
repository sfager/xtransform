using System;
using System.Collections.Generic;
using System.IO;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Conformance;

/// <summary>
/// The documents and collections a QT3 test can reach by URI: the sources of its environment that name a <c>uri</c>, the
/// environment's collections, and any file the URI itself names (<c>file:</c> or a path relative to the test-set file).
/// </summary>
internal sealed class Qt3DocumentSource : IDocumentSource
{
    private readonly Qt3Environment _environment;
    private readonly Func<string, TinyTree?> _load;
    private readonly Dictionary<string, XdmNode?> _documents = new Dictionary<string, XdmNode?>(StringComparer.Ordinal);

    /// <summary>Initializes the source for one test.</summary>
    /// <param name="environment">The test's merged environment.</param>
    /// <param name="defaultBaseUri">The URI of the directory of the test-set file, for relative references.</param>
    /// <param name="load">Parses a file into a tree, or returns null when it is missing or not well-formed.</param>
    public Qt3DocumentSource(Qt3Environment environment, string defaultBaseUri, Func<string, TinyTree?> load)
    {
        _environment = environment;
        DefaultBaseUri = defaultBaseUri;
        _load = load;
    }

    /// <inheritdoc/>
    public string? DefaultBaseUri { get; }

    /// <inheritdoc/>
    public bool TryGetDocument(string absoluteUri, out XdmNode? document)
    {
        // One node per URI for the whole test, so that doc($u) is doc($u).
        if (_documents.TryGetValue(absoluteUri, out document))
        {
            return document is not null;
        }

        document = null;
        string? file = FileFor(absoluteUri);
        TinyTree? tree = file is null ? null : _load(file);
        if (tree is not null)
        {
            document = new XdmNode(NodeHandle.ForNode(tree, 0));
        }

        _documents[absoluteUri] = document;
        return document is not null;
    }

    /// <inheritdoc/>
    public bool TryGetCollection(string? absoluteUri, out IReadOnlyList<XdmNode>? nodes)
    {
        nodes = null;
        if (!_environment.CollectionFiles.TryGetValue(absoluteUri ?? string.Empty, out List<string>? files))
        {
            return false;
        }

        List<XdmNode> list = new List<XdmNode>();
        foreach (string file in files)
        {
            if (!TryGetDocument(new Uri(file).AbsoluteUri, out XdmNode? document) || document is null)
            {
                return false;
            }

            list.Add(document);
        }

        nodes = list;
        return true;
    }

    // The file a URI stands for: a source the environment gives that URI, else the file a file: URI names.
    private string? FileFor(string absoluteUri)
    {
        if (_environment.DocumentsByUri.TryGetValue(absoluteUri, out string? declared))
        {
            return declared;
        }

        if (Uri.TryCreate(absoluteUri, UriKind.Absolute, out Uri? uri) && uri.IsFile)
        {
            return uri.LocalPath;
        }

        return null;
    }
}
