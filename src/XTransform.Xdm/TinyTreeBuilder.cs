using System;
using System.Collections.Generic;
using System.Xml;

namespace XTransform.Xdm;

/// <summary>
/// Builds a <see cref="TinyTree"/> from a stream of <see cref="IResultReceiver"/> push events.
/// After calling <see cref="EndDocument"/>, call <see cref="Build"/> to obtain the immutable tree.
/// </summary>
internal sealed class TinyTreeBuilder : IResultReceiver, IUnparsedEntityReceiver
{
    // ── Configuration ────────────────────────────────────────────────────────
    private readonly NamePool _namePool;
    private readonly string? _baseUri;
    private string? _documentUri;
    private Dictionary<int, string>? _nodeBaseUris;
    private Dictionary<string, UnparsedEntity>? _unparsedEntities;
    private List<byte>? _attributeFlags;

    // ── Node parallel lists ──────────────────────────────────────────────────
    private readonly List<byte> _kind;
    private readonly List<byte> _depth;
    private readonly List<int> _nameCode;
    private readonly List<int> _parent;
    private readonly List<int> _next;
    private readonly List<int> _textStart;
    private readonly List<int> _textLength;
    private readonly List<int> _alpha;  // first attr index per node
    private readonly List<int> _beta;   // first ns index per node

    // ── Shared text buffer ───────────────────────────────────────────────────
    private char[] _textBuffer = new char[256];
    private int _textBufferUsed;

    // ── Attribute lists ──────────────────────────────────────────────────────
    private readonly List<int> _attrParent = new List<int>(16);
    private readonly List<int> _attrNameCode = new List<int>(16);
    private readonly List<string> _attrValue = new List<string>(16);

    // ── Namespace lists ──────────────────────────────────────────────────────
    private readonly List<int> _nsParent = new List<int>(8);
    private readonly List<string> _nsPrefix = new List<string>(8);
    private readonly List<string> _nsUri = new List<string>(8);

    // ── Source positions (only when RecordPositions is set) ──────────────────
    private readonly List<int> _nodeLine = new List<int>();
    private readonly List<int> _nodeColumn = new List<int>();
    private readonly List<int> _attrLine = new List<int>();
    private readonly List<int> _attrColumn = new List<int>();
    private int _currentLine;
    private int _currentColumn;

    // ── Build state ──────────────────────────────────────────────────────────
    // Stack of open element (node) indices — used to link parent and patch next-sibling.
    private readonly Stack<int> _openElements = new Stack<int>(16);

    // Per-depth tracking of the previous sibling index so we can patch _next.
    // Key = depth, Value = node index of the most-recently-added node at that depth.
    private readonly Dictionary<int, int> _prevSiblingAtDepth = new Dictionary<int, int>(16);

    private int _currentDepth;
    private bool _built;

    // For text-merging: index (in node list) of the last node added, to detect adjacent Text events.
    private int _lastNodeIndex = -1;
    private bool _lastNodeWasText;

    /// <summary>Initializes the builder with a default node-array capacity of 64.</summary>
    internal TinyTreeBuilder(NamePool namePool, string? baseUri)
        : this(namePool, baseUri, initialNodeCapacity: 64) { }

    /// <summary>
    /// Initializes the builder. <paramref name="initialNodeCapacity"/> pre-sizes the parallel
    /// node arrays so that building N nodes with capacity &gt;= N allocates each array exactly once.
    /// This lets large loads stay within a fixed per-node byte budget.
    /// </summary>
    internal TinyTreeBuilder(NamePool namePool, string? baseUri, int initialNodeCapacity)
    {
        _namePool = namePool;
        _baseUri = baseUri;

        int c = initialNodeCapacity < 4 ? 4 : initialNodeCapacity;
        _kind = new List<byte>(c);
        _depth = new List<byte>(c);
        _nameCode = new List<int>(c);
        _parent = new List<int>(c);
        _next = new List<int>(c);
        _textStart = new List<int>(c);
        _textLength = new List<int>(c);
        _alpha = new List<int>(c);
        _beta = new List<int>(c);
    }

    /// <summary>
    /// When true the tree records the 1-based line and column of each node and attribute (see <see cref="TinyTree.TryGetPosition"/>).
    /// Must be set before the first event; costs two ints per node and per attribute.
    /// </summary>
    internal bool RecordPositions { get; set; }

    /// <summary>Sets the position given to nodes added from now on (until the next call); ignored unless <see cref="RecordPositions"/> is set.</summary>
    internal void SetPosition(int line, int column)
    {
        _currentLine = line;
        _currentColumn = column;
    }

    // ── IResultReceiver ──────────────────────────────────────────────────────

    /// <inheritdoc/>
    public void StartDocument()
    {
        ThrowIfBuilt();
        _currentDepth = 0;
        // Add the document node at index 0.
        AddNode((byte)XdmNodeKind.Document, 0, -1);
    }

    /// <inheritdoc/>
    public void EndDocument()
    {
        ThrowIfBuilt();
    }

    /// <inheritdoc/>
    public void StartElement(int nameCode, SourceSpan location)
    {
        ThrowIfBuilt();
        if (RecordPositions && location.Line > 0)
        {
            SetPosition(location.Line, location.Column);
        }

        _currentDepth++;
        int nodeIndex = AddNode((byte)XdmNodeKind.Element, (byte)_currentDepth, nameCode);
        _openElements.Push(nodeIndex);
        _lastNodeWasText = false;

        // XDM: every element has a namespace node for the xml prefix. The outermost element declares it and the others inherit it.
        if (_currentDepth == 1)
        {
            Namespace("xml", "http://www.w3.org/XML/1998/namespace");
        }

        // XSLT 2.0 §5.7.3 (namespace fixup): the namespace of the element's own name is in scope on it.
        QName elementName = _namePool.GetQName(nameCode);
        EnsureNamespaceBinding(nodeIndex, elementName.Prefix, elementName.NamespaceUri);
    }

    /// <inheritdoc/>
    public void Namespace(string prefix, string uri)
    {
        ThrowIfBuilt();
        int parentIndex = _openElements.Count > 0 ? _openElements.Peek() : 0;

        // A node for a prefix the element already has is not added again (the xml node of the outermost element is declared
        // by the builder and may also arrive as an event).
        for (int k = _nsParent.Count - 1; k >= 0 && _nsParent[k] == parentIndex; k--)
        {
            if (string.Equals(_nsPrefix[k], prefix ?? string.Empty, StringComparison.Ordinal))
            {
                return;
            }
        }

        int nsIndex = _nsParent.Count;
        _nsParent.Add(parentIndex);
        _nsPrefix.Add(prefix ?? string.Empty);
        _nsUri.Add(uri ?? string.Empty);

        // If this is the first namespace for this element, set beta.
        if (_beta[parentIndex] == -1)
        {
            _beta[parentIndex] = nsIndex;
        }
    }

    /// <inheritdoc/>
    public void Attribute(int nameCode, string value, SourceSpan location)
    {
        ThrowIfBuilt();
        int parentIndex = _openElements.Count > 0 ? _openElements.Peek() : 0;
        nameCode = ResolvePrefixConflict(nameCode, parentIndex);
        if (parentIndex > 0)
        {
            QName attributeName = _namePool.GetQName(nameCode);
            if (attributeName.Prefix.Length > 0)
            {
                EnsureNamespaceBinding(parentIndex, attributeName.Prefix, attributeName.NamespaceUri);
            }
        }

        int attrIndex = _attrParent.Count;
        _attrParent.Add(parentIndex);
        _attrNameCode.Add(nameCode);
        _attrValue.Add(value ?? string.Empty);
        if (RecordPositions)
        {
            _attrLine.Add(location.Line);
            _attrColumn.Add(location.Column);
        }

        // xml:base sets the base URI of its element, resolved against the base URI the element would otherwise have.
        if (parentIndex > 0 && !(_nodeBaseUris is not null && _nodeBaseUris.ContainsKey(parentIndex))
            && string.Equals(_namePool.GetLocalName(nameCode), "base", StringComparison.Ordinal)
            && string.Equals(_namePool.GetNamespaceUri(nameCode), BaseUriResolver.XmlNamespace, StringComparison.Ordinal))
        {
            int ancestor = _parent[parentIndex];
            SetBaseUri(parentIndex, BaseUriResolver.Resolve(value ?? string.Empty, InheritedBaseUri(ancestor)));
        }

        // If this is the first attribute for this element, set alpha.
        if (_alpha[parentIndex] == -1)
        {
            _alpha[parentIndex] = attrIndex;
        }

        // xml:id is an ID attribute in every tree, whether it was parsed or constructed (xml:id §4).
        if (string.Equals(_namePool.GetLocalName(nameCode), "id", StringComparison.Ordinal)
            && string.Equals(_namePool.GetNamespaceUri(nameCode), BaseUriResolver.XmlNamespace, StringComparison.Ordinal))
        {
            FlagLastAttribute(DtdInfo.IdFlag);
        }
    }

    // Declares prefix -> uri on the element unless that binding is already in scope there. A name in no namespace needs nothing,
    // and neither does the xml prefix. A prefix the element itself has bound to another namespace is left as it is.
    private void EnsureNamespaceBinding(int elementIndex, string prefix, string uri)
    {
        if (uri.Length == 0 || string.Equals(prefix, "xml", StringComparison.Ordinal))
        {
            return;
        }

        int element = elementIndex;
        while (element > 0 && _kind[element] == (byte)XdmNodeKind.Element)
        {
            for (int k = _beta[element]; k >= 0 && k < _nsParent.Count && _nsParent[k] == element; k++)
            {
                if (string.Equals(_nsPrefix[k], prefix, StringComparison.Ordinal))
                {
                    if (string.Equals(_nsUri[k], uri, StringComparison.Ordinal) || element == elementIndex)
                    {
                        return;
                    }

                    element = -1;
                    break;
                }
            }

            if (element < 0)
            {
                break;
            }

            element = _parent[element];
        }

        Namespace(prefix, uri);
    }

    // XSLT 2.0 §5.7.3 (namespace fixup): two names of one element may not use the same non-empty prefix for different namespaces,
    // so the later attribute gets a prefix of its own (ns0, ns1, ...), which keeps the lexical names of the attributes distinct.
    private int ResolvePrefixConflict(int nameCode, int elementIndex)
    {
        QName name = _namePool.GetQName(nameCode);
        if (name.Prefix.Length == 0 || name.NamespaceUri.Length == 0 || elementIndex <= 0)
        {
            return nameCode;
        }

        bool Conflicts(string prefix)
        {
            QName element = _namePool.GetQName(_nameCode[elementIndex]);
            if (string.Equals(element.Prefix, prefix, StringComparison.Ordinal)
                && !string.Equals(element.NamespaceUri, name.NamespaceUri, StringComparison.Ordinal))
            {
                return true;
            }

            for (int a = _alpha[elementIndex]; a >= 0 && a < _attrParent.Count && _attrParent[a] == elementIndex; a++)
            {
                QName other = _namePool.GetQName(_attrNameCode[a]);
                if (string.Equals(other.Prefix, prefix, StringComparison.Ordinal)
                    && !string.Equals(other.NamespaceUri, name.NamespaceUri, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        if (!Conflicts(name.Prefix))
        {
            return nameCode;
        }

        for (int n = 0; ; n++)
        {
            string candidate = "ns" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!Conflicts(candidate) && !string.Equals(_namePool.GetQName(_nameCode[elementIndex]).Prefix, candidate, StringComparison.Ordinal))
            {
                return _namePool.Allocate(candidate, name.NamespaceUri, name.LocalName);
            }
        }
    }

    // <!ENTITY name SYSTEM "uri" NDATA notation> and <!ENTITY name PUBLIC "id" "uri" NDATA notation> in the internal subset.
    private static readonly System.Text.RegularExpressions.Regex s_unparsedEntity = new System.Text.RegularExpressions.Regex(
        @"<!ENTITY\s+([^\s%]+)\s+(?:PUBLIC\s+(?:""([^""]*)""|'([^']*)')\s+(?:""([^""]*)""|'([^']*)')|SYSTEM\s+(?:""([^""]*)""|'([^']*)'))\s+NDATA\s",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <inheritdoc/>
    public void UnparsedEntities(IReadOnlyDictionary<string, UnparsedEntity> entities)
    {
        _unparsedEntities ??= new Dictionary<string, UnparsedEntity>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, UnparsedEntity> entity in entities)
        {
            _unparsedEntities[entity.Key] = entity.Value;
        }
    }

    /// <summary>Records the unparsed entities the internal DTD subset declares, their system identifiers resolved against <paramref name="baseUri"/>.</summary>
    internal void AddUnparsedEntities(string internalSubset, string baseUri)
    {
        foreach (System.Text.RegularExpressions.Match m in s_unparsedEntity.Matches(internalSubset ?? string.Empty))
        {
            string publicId = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : string.Empty;
            string system = m.Groups[4].Success ? m.Groups[4].Value : m.Groups[5].Success ? m.Groups[5].Value : m.Groups[6].Success ? m.Groups[6].Value : m.Groups[7].Value;
            _unparsedEntities ??= new Dictionary<string, UnparsedEntity>(StringComparer.Ordinal);
            _unparsedEntities[m.Groups[1].Value] = new UnparsedEntity(BaseUriResolver.Resolve(system, baseUri), publicId);
        }
    }

    /// <summary>Records that the tree knows which attributes are IDs (a DTD declares some), even if none is in use.</summary>
    internal void FlagIdInformation() => _attributeFlags ??= new List<byte>();

    /// <summary>Flags the attribute added last as an ID and / or an IDREF (see <see cref="DtdInfo"/>).</summary>
    internal void FlagLastAttribute(byte flags)
    {
        _attributeFlags ??= new List<byte>();
        while (_attributeFlags.Count < _attrParent.Count)
        {
            _attributeFlags.Add(0);
        }

        _attributeFlags[_attrParent.Count - 1] |= flags;
    }

    /// <summary>Sets the base URI of the element that is open now (a copy keeps the base URI of the node it was copied from).</summary>
    internal void SetCurrentBaseUri(string baseUri)
    {
        if (_openElements.Count > 0)
        {
            SetBaseUri(_openElements.Peek(), baseUri);
        }
    }

    private void SetBaseUri(int nodeIndex, string baseUri)
    {
        _nodeBaseUris ??= new Dictionary<int, string>();
        _nodeBaseUris[nodeIndex] = baseUri;
    }

    private string? InheritedBaseUri(int nodeIndex)
    {
        for (int i = nodeIndex; i >= 0; i = _parent[i])
        {
            if (_nodeBaseUris is not null && _nodeBaseUris.TryGetValue(i, out string? found))
            {
                return found;
            }
        }

        return _baseUri;
    }

    /// <inheritdoc/>
    public void EndElement()
    {
        ThrowIfBuilt();
        if (_openElements.Count == 0)
        {
            throw new InvalidOperationException("EndElement without matching StartElement.");
        }

        _openElements.Pop();
        // Remove any "last sibling" tracking for child depth (the children of the element
        // that is now closing).  The element's own sibling slot (_currentDepth) must remain
        // so that the next sibling at the same depth can find it.
        _prevSiblingAtDepth.Remove(_currentDepth + 1);
        _currentDepth--;
        _lastNodeWasText = false;
    }

    /// <inheritdoc/>
    public void Text(string text)
    {
        ThrowIfBuilt();
        if (text is null || text.Length == 0)
        {
            return;
        }

        // Text merging: if the previous node at this depth was a text node, extend it.
        if (_lastNodeWasText && _lastNodeIndex >= 0)
        {
            // Extend the last text node's content.
            int existingStart = _textStart[_lastNodeIndex];
            int existingLen = _textLength[_lastNodeIndex];

            // The last text node's content must end exactly at _textBufferUsed
            // for us to safely extend it (adjacent Text calls only; no interleaved events).
            if (existingStart + existingLen == _textBufferUsed)
            {
                AppendToTextBuffer(text);
                _textLength[_lastNodeIndex] = _textBufferUsed - existingStart;
                return;
            }
        }

        // New text node.
        int start = _textBufferUsed;
        AppendToTextBuffer(text);
        int nodeIndex = AddNode((byte)XdmNodeKind.Text, (byte)(_currentDepth + 1), -1);
        _textStart[nodeIndex] = start;
        _textLength[nodeIndex] = _textBufferUsed - start;
        _lastNodeWasText = true;
    }

    /// <summary>Adds a zero-length text node (kept as a node, never merged); used when a sequence constructor yields one as an item.</summary>
    internal void ZeroLengthText()
    {
        ThrowIfBuilt();
        int nodeIndex = AddNode((byte)XdmNodeKind.Text, (byte)(_currentDepth + 1), -1);
        _textStart[nodeIndex] = _textBufferUsed;
        _textLength[nodeIndex] = 0;
        _lastNodeWasText = false;
    }

    /// <inheritdoc/>
    public void Comment(string text)
    {
        ThrowIfBuilt();
        int start = _textBufferUsed;
        AppendToTextBuffer(text ?? string.Empty);
        int nodeIndex = AddNode((byte)XdmNodeKind.Comment, (byte)(_currentDepth + 1), -1);
        _textStart[nodeIndex] = start;
        _textLength[nodeIndex] = _textBufferUsed - start;
        _lastNodeWasText = false;
    }

    /// <inheritdoc/>
    public void ProcessingInstruction(string target, string data)
    {
        ThrowIfBuilt();
        // Store target and data as combined content; target is the nameCode.
        // For PI, we store the data in the text buffer and use nameCode for target.
        int dataStart = _textBufferUsed;
        AppendToTextBuffer(data ?? string.Empty);
        int nodeIndex = AddNode((byte)XdmNodeKind.ProcessingInstruction, (byte)(_currentDepth + 1), -1);
        _textStart[nodeIndex] = dataStart;
        _textLength[nodeIndex] = _textBufferUsed - dataStart;

        // Store the PI target in the nameCode slot using the name pool.
        _nameCode[nodeIndex] = _namePool.Allocate(string.Empty, target ?? string.Empty);
        _lastNodeWasText = false;
    }

    /// <inheritdoc/>
    public void Append(XdmItem item)
    {
        // P1-08 scope: appending non-nodes at the document level is not required.
        throw new NotSupportedException(
            "Append is not supported by TinyTreeBuilder in P1-08; use StartElement/Text/etc.");
    }

    // ── Build ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Finalises the builder and returns the immutable <see cref="TinyTree"/>.
    /// Must be called after <see cref="EndDocument"/>.
    /// </summary>
    internal TinyTree Build()
    {
        ThrowIfBuilt();
        _built = true;

        int nodeCount = _kind.Count;
        int attrCount = _attrParent.Count;
        int nsCount = _nsParent.Count;

        // Trim text buffer.
        char[] textBuffer = new char[_textBufferUsed];
        Array.Copy(_textBuffer, 0, textBuffer, 0, _textBufferUsed);

        return new TinyTree(
            _namePool,
            _baseUri,
            _kind.ToArray(),
            _depth.ToArray(),
            _nameCode.ToArray(),
            _parent.ToArray(),
            _next.ToArray(),
            _textStart.ToArray(),
            _textLength.ToArray(),
            _alpha.ToArray(),
            _beta.ToArray(),
            textBuffer,
            _attrParent.ToArray(),
            _attrNameCode.ToArray(),
            _attrValue.ToArray(),
            attrCount,
            _nsParent.ToArray(),
            _nsPrefix.ToArray(),
            _nsUri.ToArray(),
            nsCount,
            _documentUri,
            _nodeBaseUris,
            _unparsedEntities,
            _attributeFlags?.ToArray(),
            RecordPositions ? _nodeLine.ToArray() : null,
            RecordPositions ? _nodeColumn.ToArray() : null,
            RecordPositions ? _attrLine.ToArray() : null,
            RecordPositions ? _attrColumn.ToArray() : null);
    }

    // ── Static factory ────────────────────────────────────────────────────────

    /// <summary>
    /// Loads a complete XML document from <paramref name="reader"/> and returns the resulting tree.
    /// The caller is responsible for configuring the reader (DtdProcessing.Prohibit recommended).
    /// </summary>
    /// <param name="reader">The XML source.</param>
    /// <param name="namePool">The name pool the tree's names are allocated from.</param>
    /// <param name="stripWhitespace">
    /// When supplied, called with the namespace URI and local name of each element: returning true drops the
    /// whitespace-only text nodes among its children (XSLT 2.0 §4.3 xsl:strip-space), unless
    /// <c>xml:space="preserve"</c> is in effect for that element.
    /// </param>
    /// <param name="recordPositions">
    /// Record the line and column of every node and attribute, taken from the reader's <see cref="IXmlLineInfo"/>
    /// (silently off when the reader has none).
    /// </param>
    public static TinyTree Load(XmlReader reader, NamePool namePool, Func<string, string, bool>? stripWhitespace = null, bool recordPositions = false)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }

        if (namePool is null)
        {
            throw new ArgumentNullException(nameof(namePool));
        }
#pragma warning restore CA1510

        string? baseUri = null;
        try
        {
            baseUri = string.IsNullOrEmpty(reader.BaseURI) ? null : reader.BaseURI;
        }
        catch (NotSupportedException)
        {
            // Some XmlReader implementations don't support BaseURI.
        }

        TinyTreeBuilder builder = new TinyTreeBuilder(namePool, baseUri);
        builder._documentUri = baseUri;
        IXmlLineInfo? lineInfo = recordPositions ? reader as IXmlLineInfo : null;
        builder.RecordPositions = lineInfo is not null && lineInfo.HasLineInfo();
        builder.StartDocument();

        // Per open element: is xml:space="preserve" in effect, and are its whitespace-only children stripped.
        Stack<SpaceFrame> frames = new Stack<SpaceFrame>();
        DtdInfo? dtd = null;

        while (reader.Read())
        {
            if (builder.RecordPositions)
            {
                builder.SetPosition(lineInfo!.LineNumber, lineInfo.LinePosition);
            }

            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                {
                    int nameCode = namePool.Allocate(reader.Prefix, reader.NamespaceURI ?? string.Empty, reader.LocalName);
                    string elementName = reader.Name;
                    builder.StartElement(nameCode, HereSpan(builder, lineInfo));

                    // Emit namespace declarations before attributes.
                    bool? spacePreserve = null;
                    if (reader.MoveToFirstAttribute())
                    {
                        // First pass: namespaces.
                        do
                        {
                            if (string.Equals(reader.Prefix, "xmlns", StringComparison.Ordinal))
                            {
                                // Prefixed namespace: xmlns:foo="uri"
                                builder.Namespace(reader.LocalName, reader.Value);
                            }
                            else if (string.Equals(reader.LocalName, "xmlns", StringComparison.Ordinal)
                                     && string.IsNullOrEmpty(reader.Prefix))
                            {
                                // Default namespace: xmlns="uri"
                                builder.Namespace(string.Empty, reader.Value);
                            }
                        }
                        while (reader.MoveToNextAttribute());

                        // Second pass: regular attributes.
                        reader.MoveToFirstAttribute();
                        do
                        {
                            if (!string.Equals(reader.Prefix, "xmlns", StringComparison.Ordinal) &&
                                !(string.Equals(reader.LocalName, "xmlns", StringComparison.Ordinal)
                                  && string.IsNullOrEmpty(reader.Prefix)))
                            {
                                int attrNameCode = namePool.Allocate(reader.Prefix, reader.NamespaceURI ?? string.Empty, reader.LocalName);
                                builder.Attribute(attrNameCode, reader.Value, HereSpan(builder, lineInfo));
                                byte idFlags = (string.Equals(reader.Prefix, "xml", StringComparison.Ordinal) && string.Equals(reader.LocalName, "id", StringComparison.Ordinal))
                                    ? DtdInfo.IdFlag
                                    : dtd?.AttributeFlags(elementName, reader.Name) ?? 0;
                                if (idFlags != 0)
                                {
                                    builder.FlagLastAttribute(idFlags);
                                }


                                if (string.Equals(reader.Prefix, "xml", StringComparison.Ordinal) &&
                                    string.Equals(reader.LocalName, "space", StringComparison.Ordinal))
                                {
                                    spacePreserve = string.Equals(reader.Value, "preserve", StringComparison.Ordinal)
                                        ? true
                                        : string.Equals(reader.Value, "default", StringComparison.Ordinal) ? false : (bool?)null;
                                }
                            }
                        }
                        while (reader.MoveToNextAttribute());

                        reader.MoveToElement();
                    }

                    if (reader.IsEmptyElement)
                    {
                        builder.EndElement();
                    }
                    else
                    {
                        // xml:space is inherited; a value other than preserve / default leaves it unchanged.
                        bool preserve = spacePreserve ?? (frames.Count > 0 && frames.Peek().Preserve);
                        // Whitespace in element-only content is not data; xsl:strip-space strips more (XSLT 2.0 §4.3).
                        bool strip = (dtd is not null && dtd.IsElementOnly(elementName))
                                     || (stripWhitespace is not null && !preserve &&
                                         stripWhitespace(reader.NamespaceURI ?? string.Empty, reader.LocalName));
                        frames.Push(new SpaceFrame(preserve, strip));
                    }

                    break;
                }

                case XmlNodeType.EndElement:
                    builder.EndElement();
                    if (frames.Count > 0)
                    {
                        frames.Pop();
                    }

                    break;

                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    // Whitespace in the prolog or epilog is not part of the data model (XDM §6.1).
                    if (reader.Depth > 0 && !(frames.Count > 0 && frames.Peek().Strip))
                    {
                        builder.Text(reader.Value);
                    }

                    break;

                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                    // XSLT 2.0 §4.3: a text node consisting solely of whitespace is stripped however it was written.
                    if (!(frames.Count > 0 && frames.Peek().Strip && IsXmlWhitespace(reader.Value)))
                    {
                        builder.Text(reader.Value);
                    }

                    break;

                case XmlNodeType.Comment:
                    builder.Comment(reader.Value);
                    break;

                case XmlNodeType.ProcessingInstruction:
                    builder.ProcessingInstruction(reader.Name, reader.Value);
                    break;

                case XmlNodeType.DocumentType:
                    builder.AddUnparsedEntities(reader.Value, reader.BaseURI);
                    DtdInfo parsed = DtdInfo.Parse(reader.Value);
                    dtd = parsed.IsEmpty ? null : parsed;
                    if (parsed.DeclaresIds)
                    {
                        builder.FlagIdInformation();
                    }
                    break;

                case XmlNodeType.XmlDeclaration:
                case XmlNodeType.EntityReference:
                case XmlNodeType.Entity:
                case XmlNodeType.Notation:
                case XmlNodeType.EndEntity:
                    // Ignore these node types.
                    break;

                default:
                    break;
            }
        }

        builder.EndDocument();
        return builder.Build();
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    // The reader's current position as a span (the attribute's own position while the reader is on an attribute), or none when not recording.
    private static SourceSpan HereSpan(TinyTreeBuilder builder, IXmlLineInfo? lineInfo) =>
        builder.RecordPositions ? new SourceSpan(null, lineInfo!.LineNumber, lineInfo.LinePosition) : SourceSpan.None;

    private readonly struct SpaceFrame
    {
        public SpaceFrame(bool preserve, bool strip)
        {
            Preserve = preserve;
            Strip = strip;
        }

        public bool Preserve { get; }

        public bool Strip { get; }
    }

    // True when every character is XML whitespace (#x20, #x9, #xA, #xD); the empty string counts.
    private static bool IsXmlWhitespace(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c != ' ' && c != '\t' && c != '\n' && c != '\r')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Adds a new node entry to all parallel lists and wires up parent/sibling links.
    /// Returns the new node index.
    /// </summary>
    private int AddNode(byte kind, byte depth, int nameCode)
    {
        int nodeIndex = _kind.Count;

        _kind.Add(kind);
        _depth.Add(depth);
        _nameCode.Add(nameCode);
        _textStart.Add(0);
        _textLength.Add(0);
        _alpha.Add(-1);
        _beta.Add(-1);
        _next.Add(-1);  // will be patched when next sibling appears

        // Set parent.
        int parentIndex = -1;
        if (_openElements.Count > 0)
        {
            parentIndex = _openElements.Peek();
        }
        else if (nodeIndex > 0)
        {
            // Top-level nodes under the document node.
            parentIndex = 0;
        }
        _parent.Add(parentIndex);

        // Patch the previous sibling at this depth to point to us.
        if (_prevSiblingAtDepth.TryGetValue(depth, out int prevSibling))
        {
            _next[prevSibling] = nodeIndex;
        }
        _prevSiblingAtDepth[depth] = nodeIndex;

        if (RecordPositions)
        {
            _nodeLine.Add(_currentLine);
            _nodeColumn.Add(_currentColumn);
        }

        _lastNodeIndex = nodeIndex;
        return nodeIndex;
    }

    /// <summary>Appends <paramref name="text"/> to the shared character buffer, growing as needed.</summary>
    private void AppendToTextBuffer(string text)
    {
        int needed = _textBufferUsed + text.Length;
        if (needed > _textBuffer.Length)
        {
            int newSize = Math.Max(needed, _textBuffer.Length * 2);
            char[] newBuffer = new char[newSize];
            Array.Copy(_textBuffer, 0, newBuffer, 0, _textBufferUsed);
            _textBuffer = newBuffer;
        }

        text.CopyTo(0, _textBuffer, _textBufferUsed, text.Length);
        _textBufferUsed += text.Length;
    }

    private void ThrowIfBuilt()
    {
        if (_built)
        {
            throw new InvalidOperationException("TinyTreeBuilder.Build() has already been called.");
        }
    }
}
