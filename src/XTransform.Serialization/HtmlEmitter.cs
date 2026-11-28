// XSLT 2.0 and XQuery 1.0 Serialization §7 — method="html".
//   No XML declaration and no namespace declarations; empty elements have a start tag only; boolean attributes are minimized; the text of
//   script and style is not escaped; processing instructions end with ">"; an optional DOCTYPE comes before the root element. The
//   <meta http-equiv> element and the escaping of URI attributes are done upstream by HtmlOutputFilter.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XTransform.Xdm;

namespace XTransform.Serialization;

/// <summary>Serialization parameters for <see cref="HtmlEmitter"/>.</summary>
internal sealed class HtmlEmitterOptions
{
    /// <summary>Output encoding. Default UTF-8.</summary>
    public Encoding Encoding { get; init; } = new UTF8Encoding(false);

    /// <summary><c>byte-order-mark</c>; <see langword="null"/> means the encoding's default.</summary>
    public bool? ByteOrderMark { get; init; }

    /// <summary><c>indent</c>: add whitespace around block-level elements.</summary>
    public bool Indent { get; init; }

    /// <summary><c>doctype-public</c>.</summary>
    public string? DoctypePublic { get; init; }

    /// <summary><c>doctype-system</c>.</summary>
    public string? DoctypeSystem { get; init; }

    /// <summary>HTML 5: the void-element list grows, and XHTML-namespace elements are written as HTML elements.</summary>
    public bool Html5 { get; init; }

    /// <summary>Text between raw-span markers (<see cref="RawSpan"/>) is written as it is, without escaping.</summary>
    public bool RawSpans { get; init; }
}

/// <summary>
/// <see cref="IResultReceiver"/> that serialises to HTML text. Place a <see cref="SequenceNormalizer"/> in front of it. With
/// <see cref="HtmlEmitterOptions.Indent"/> set the emitter buffers the document and replays it with indentation at the end.
/// </summary>
internal sealed class HtmlEmitter : IResultReceiver, IDisposable
{
    private const string IndentUnit = "  ";

    private readonly TextWriter _text;
    private readonly bool _ownsText;
    private readonly NamePool _pool;
    private readonly HtmlEmitterOptions _options;
    private readonly List<RecordedEvent>? _recorded;
    private readonly Stack<Frame> _open = new Stack<Frame>();

    private bool _hasPending;
    private int _pendingName;
    private readonly List<int> _pendingAttributeNames = new List<int>();
    private readonly List<string> _pendingAttributeValues = new List<string>();
    private int _docDepth;
    private bool _doctypeDone;
    private bool _finished;

    /// <summary>Initializes an emitter over <paramref name="text"/>; the caller owns the encoding of the writer.</summary>
    public HtmlEmitter(TextWriter text, NamePool pool, HtmlEmitterOptions options, bool ownsWriter = false)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (pool is null)
        {
            throw new ArgumentNullException(nameof(pool));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
#pragma warning restore CA1510

        _text = options.RawSpans ? new RawSpanWriter(text, ownsWriter) : text;
        _ownsText = ownsWriter;
        _pool = pool;
        _options = options;
        _recorded = options.Indent ? new List<RecordedEvent>() : null;
    }

    /// <summary>Creates an emitter that encodes to <paramref name="stream"/>, which is left open when the emitter is disposed.</summary>
    public static HtmlEmitter Create(Stream stream, NamePool pool, HtmlEmitterOptions options)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
#pragma warning restore CA1510

        StreamWriter writer = new StreamWriter(
            stream,
            EncodingResolver.Resolve(options.Encoding, options.ByteOrderMark, characterReferences: true),
            1024,
            leaveOpen: true)
        {
            NewLine = "\n",
        };
        return new HtmlEmitter(writer, pool, options, ownsWriter: true);
    }

    // ── IResultReceiver ────────────────────────────────────────────────────

    /// <inheritdoc/>
    public void StartDocument() => _docDepth++;

    /// <inheritdoc/>
    public void EndDocument()
    {
        if (_docDepth == 0)
        {
            return;
        }

        _docDepth--;
        if (_docDepth == 0)
        {
            Finish();
        }
    }

    /// <inheritdoc/>
    public void StartElement(int nameCode, SourceSpan location)
    {
        if (_recorded is not null)
        {
            _recorded.Add(new RecordedEvent(EventKind.Start, nameCode, null, null));
            return;
        }

        CoreStartElement(nameCode);
    }

    /// <inheritdoc/>
    public void Namespace(string prefix, string uri)
    {
        // The html method writes no namespace declarations (Serialization 2.0 §7.1).
    }

    /// <inheritdoc/>
    public void Attribute(int nameCode, string value, SourceSpan location)
    {
        if (_recorded is not null)
        {
            _recorded.Add(new RecordedEvent(EventKind.Attribute, nameCode, value, null));
            return;
        }

        CoreAttribute(nameCode, value);
    }

    /// <inheritdoc/>
    public void EndElement()
    {
        if (_recorded is not null)
        {
            _recorded.Add(new RecordedEvent(EventKind.End, 0, null, null));
            return;
        }

        CoreEndElement();
    }

    /// <inheritdoc/>
    public void Text(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (_recorded is not null)
        {
            _recorded.Add(new RecordedEvent(EventKind.Text, 0, text, null));
            return;
        }

        CoreText(text);
    }

    /// <inheritdoc/>
    public void Comment(string text)
    {
        if (_recorded is not null)
        {
            _recorded.Add(new RecordedEvent(EventKind.Comment, 0, text, null));
            return;
        }

        CoreComment(text);
    }

    /// <inheritdoc/>
    public void ProcessingInstruction(string target, string data)
    {
        if (_recorded is not null)
        {
            _recorded.Add(new RecordedEvent(EventKind.ProcessingInstruction, 0, target, data));
            return;
        }

        CoreProcessingInstruction(target, data);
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

            case XdmNode node when node.NodeKind == XdmNodeKind.Namespace:
                return;

            case XdmNode node:
                TinyTreeEmitter.EmitSubtree(node.Handle.Tree, node.Handle.Index, this);
                return;
        }
    }

    /// <summary>Flushes any buffered output. Disposes the underlying writer when owned.</summary>
    public void Dispose()
    {
        Finish();
        if (_ownsText)
        {
            _text.Dispose();
        }
    }

    private void Finish()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        if (_recorded is not null)
        {
            Replay(_recorded);
        }

        FlushPendingStart();
        _text.Flush();
    }

    // ── Core writers ───────────────────────────────────────────────────────

    private void CoreStartElement(int nameCode)
    {
        FlushPendingStart();
        if (_open.Count == 0 && !_doctypeDone)
        {
            WriteDoctype(_pool.GetQName(nameCode));
        }

        _hasPending = true;
        _pendingName = nameCode;
    }

    private void CoreAttribute(int nameCode, string value)
    {
        if (_hasPending)
        {
            _pendingAttributeNames.Add(nameCode);
            _pendingAttributeValues.Add(value);
        }
    }

    private void FlushPendingStart()
    {
        if (!_hasPending)
        {
            return;
        }

        _hasPending = false;
        QName element = _pool.GetQName(_pendingName);
        bool isHtml = IsHtmlElement(element);
        string name = isHtml ? element.LocalName : QualifiedName(element);
        bool isVoid = isHtml && HtmlNames.IsVoid(element.LocalName, _options.Html5);

        StringBuilder sb = new StringBuilder("<").Append(name);
        for (int i = 0; i < _pendingAttributeNames.Count; i++)
        {
            QName attribute = _pool.GetQName(_pendingAttributeNames[i]);
            string value = _pendingAttributeValues[i];
            sb.Append(' ').Append(QualifiedName(attribute));
            bool minimized = isHtml
                && attribute.NamespaceUri.Length == 0
                && HtmlNames.IsBooleanAttribute(attribute.LocalName)
                && string.Equals(attribute.LocalName, value, StringComparison.OrdinalIgnoreCase);
            if (!minimized)
            {
                sb.Append("=\"");
                AppendAttributeValue(sb, value);
                sb.Append('"');
            }
        }

        sb.Append('>');
        _text.Write(sb.ToString());
        _pendingAttributeNames.Clear();
        _pendingAttributeValues.Clear();
        _open.Push(new Frame(name, isHtml && HtmlNames.IsRawText(element.LocalName), isVoid));
    }

    private void CoreEndElement()
    {
        FlushPendingStart();
        if (_open.Count == 0)
        {
            return;
        }

        Frame frame = _open.Pop();
        if (!frame.Void)
        {
            _text.Write("</" + frame.Name + ">");
        }
    }

    private void CoreText(string text)
    {
        FlushPendingStart();
        if (_open.Count > 0 && _open.Peek().RawText)
        {
            CheckCharacters(text);
            _text.Write(text);
            return;
        }

        StringBuilder sb = new StringBuilder(text.Length + 8);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            switch (c)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                default:
                    CheckCharacter(c);
                    sb.Append(c);
                    break;
            }
        }

        _text.Write(sb.ToString());
    }

    private void CoreComment(string text)
    {
        FlushPendingStart();
        _text.Write("<!--" + text + "-->");
    }

    private void CoreProcessingInstruction(string target, string data)
    {
        FlushPendingStart();

        // The html method ends a processing instruction with ">", so ">" inside it cannot be represented (Serialization 2.0 §7.1).
#pragma warning disable CA2249 // string.Contains(char) is not available on netstandard2.0
        if (data.IndexOf('>') >= 0)
#pragma warning restore CA2249
        {
            throw new XsltDynamicException(
                XsltErrors.SERE0015,
                "A processing instruction containing '>' cannot be serialized with the html output method",
                SourceSpan.None);
        }

        _text.Write(data.Length == 0 ? "<?" + target + ">" : "<?" + target + " " + data + ">");
    }

    private void CoreIndent(int depth)
    {
        FlushPendingStart();
        _text.Write("\n" + new string(' ', depth * IndentUnit.Length));
    }

    // ── Details ────────────────────────────────────────────────────────────

    // An element the html method treats as an HTML element: no namespace, or (HTML 5) the XHTML namespace written without a prefix.
    private bool IsHtmlElement(QName element) =>
        element.NamespaceUri.Length == 0
        || (_options.Html5 && string.Equals(element.NamespaceUri, HtmlNames.XhtmlNamespace, StringComparison.Ordinal));

    private static string QualifiedName(QName name) =>
        name.Prefix.Length > 0 ? name.Prefix + ":" + name.LocalName : name.LocalName;

    // Attribute values: "&" is escaped unless an attribute value template-like "&{" follows; "<" and ">" are left alone (Serialization 2.0 §7.1).
    private static void AppendAttributeValue(StringBuilder sb, string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '&':
                    sb.Append(i + 1 < value.Length && value[i + 1] == '{' ? "&" : "&amp;");
                    break;
                case '"':
                    sb.Append("&quot;");
                    break;
                default:
                    CheckCharacter(c);
                    sb.Append(c);
                    break;
            }
        }
    }

    private static void CheckCharacters(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            CheckCharacter(text[i]);
        }
    }

    // Serialization 2.0 §7.1: the html method cannot represent the characters #x7F-#x9F.
    private static void CheckCharacter(char c)
    {
        if (c >= '\u007F' && c <= '\u009F')
        {
            throw new XsltDynamicException(
                XsltErrors.SERE0014,
                $"The character U+{(int)c:X4} cannot be serialized with the html output method",
                SourceSpan.None);
        }
    }

    private void WriteDoctype(QName root)
    {
        _doctypeDone = true;
        string? publicId = _options.DoctypePublic;
        string? systemId = _options.DoctypeSystem;
        StringBuilder sb;
        if (publicId is not null || systemId is not null)
        {
            sb = new StringBuilder(_options.Html5 ? "<!DOCTYPE html" : "<!DOCTYPE HTML");
            if (publicId is not null)
            {
                sb.Append(" PUBLIC ").Append(Quote(publicId));
                if (systemId is not null)
                {
                    sb.Append(' ').Append(Quote(systemId));
                }
            }
            else
            {
                sb.Append(" SYSTEM ").Append(Quote(systemId!));
            }

            sb.Append('>');
        }
        else if (_options.Html5 && string.Equals(root.LocalName, "html", StringComparison.OrdinalIgnoreCase))
        {
            sb = new StringBuilder("<!DOCTYPE html>");
        }
        else
        {
            return;
        }

        if (_options.Indent)
        {
            sb.Append('\n');
        }

        _text.Write(sb.ToString());
    }

#pragma warning disable CA2249 // string.Contains(char) is not available on netstandard2.0
    private static string Quote(string value) =>
        value.IndexOf('"') >= 0 ? "'" + value + "'" : "\"" + value + "\"";
#pragma warning restore CA2249

    // ── Indent replay ──────────────────────────────────────────────────────

    // Serialization 2.0 §7.1: whitespace is only added between the children of an element that has no text children, is not
    // preformatted, and around elements that are not inline.
    private void Replay(List<RecordedEvent> events)
    {
        bool[] hasText = new bool[events.Count];
        Stack<int> open = new Stack<int>();
        for (int i = 0; i < events.Count; i++)
        {
            switch (events[i].Kind)
            {
                case EventKind.Start:
                    open.Push(i);
                    break;
                case EventKind.End:
                    open.Pop();
                    break;
                case EventKind.Text:
                    if (open.Count > 0)
                    {
                        hasText[open.Peek()] = true;
                    }

                    break;
            }
        }

        Stack<IndentFrame> frames = new Stack<IndentFrame>();
        int topLevelItems = 0;
        for (int i = 0; i < events.Count; i++)
        {
            RecordedEvent e = events[i];
            switch (e.Kind)
            {
                case EventKind.Start:
                {
                    QName q = _pool.GetQName(e.NameCode);
                    bool inline = IsHtmlElement(q) && HtmlNames.IsInline(q.LocalName);
                    BeforeChild(frames, ref topLevelItems, inline);
                    CoreStartElement(e.NameCode);
                    bool indentable = !hasText[i] && !(IsHtmlElement(q) && HtmlNames.IsPreformatted(q.LocalName)) && !inline;
                    frames.Push(new IndentFrame(indentable));
                    break;
                }

                case EventKind.Comment:
                    BeforeChild(frames, ref topLevelItems, inline: false);
                    CoreComment(e.First!);
                    break;

                case EventKind.ProcessingInstruction:
                    BeforeChild(frames, ref topLevelItems, inline: false);
                    CoreProcessingInstruction(e.First!, e.Second!);
                    break;

                case EventKind.Attribute:
                    CoreAttribute(e.NameCode, e.First!);
                    break;

                case EventKind.Text:
                    CoreText(e.First!);
                    break;

                case EventKind.End:
                {
                    IndentFrame frame = frames.Pop();
                    if (frame.Indentable && frame.HadChild)
                    {
                        CoreIndent(frames.Count);
                    }

                    CoreEndElement();
                    break;
                }
            }
        }
    }

    private void BeforeChild(Stack<IndentFrame> frames, ref int topLevelItems, bool inline)
    {
        if (frames.Count == 0)
        {
            if (topLevelItems++ > 0)
            {
                _text.Write("\n");
            }

            return;
        }

        IndentFrame parent = frames.Peek();
        if (parent.Indentable && !inline)
        {
            parent.HadChild = true;
            CoreIndent(frames.Count);
        }
    }

    private enum EventKind
    {
        Start,
        End,
        Attribute,
        Text,
        Comment,
        ProcessingInstruction,
    }

    private readonly struct RecordedEvent
    {
        public RecordedEvent(EventKind kind, int nameCode, string? first, string? second)
        {
            Kind = kind;
            NameCode = nameCode;
            First = first;
            Second = second;
        }

        public EventKind Kind { get; }
        public int NameCode { get; }
        public string? First { get; }
        public string? Second { get; }
    }

    private sealed class Frame
    {
        public Frame(string name, bool rawText, bool isVoid)
        {
            Name = name;
            RawText = rawText;
            Void = isVoid;
        }

        public string Name { get; }
        public bool RawText { get; }
        public bool Void { get; }
    }

    private sealed class IndentFrame
    {
        public IndentFrame(bool indentable)
        {
            Indentable = indentable;
        }

        public bool Indentable { get; }
        public bool HadChild { get; set; }
    }
}
