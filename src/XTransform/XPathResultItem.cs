using System;
using System.IO;
using System.Xml;
using XTransform.Serialization;
using XTransform.Xdm;

namespace XTransform;

/// <summary>One item of an <see cref="XPathResult"/>: a node or an atomic value.</summary>
public sealed class XPathResultItem
{
    private XPathResultItem(XPathItemKind kind, string typeName, string stringValue, string? xml, XdmNode? node, int? line, int? column)
    {
        Kind = kind;
        TypeName = typeName;
        StringValue = stringValue;
        Xml = xml;
        Node = node;
        Line = line;
        Column = column;
    }

    /// <summary>What kind of item this is.</summary>
    public XPathItemKind Kind { get; }

    /// <summary>For a node a label such as <c>element(invoice)</c> or <c>attribute(id)</c>; for an atomic value its type, such as <c>xs:integer</c>.</summary>
    public string TypeName { get; }

    /// <summary>The string value of the item (<c>fn:string</c>).</summary>
    public string StringValue { get; }

    /// <summary>The serialized XML of a node (indented, without an XML declaration); <see langword="null"/> for an atomic value.</summary>
    public string? Xml { get; }

    /// <summary>The node, or <see langword="null"/> for an atomic value.</summary>
    public XdmNode? Node { get; }

    /// <summary>The 1-based line of a node in the source text; <see langword="null"/> unless <see cref="XPathEvaluatorOptions.RecordSourcePositions"/> was set and the node was read from text.</summary>
    public int? Line { get; }

    /// <summary>The 1-based column of a node in the source text; see <see cref="Line"/>.</summary>
    public int? Column { get; }

    /// <inheritdoc/>
    public override string ToString() => TypeName + ": " + StringValue;

    internal static XPathResultItem Create(XdmItem item)
    {
        if (item is XdmAtomicValue atomic)
        {
            return new XPathResultItem(
                XPathItemKind.Atomic,
                "xs:" + CastTable.GetXsLocalName(atomic.TypeCode),
                atomic.GetStringValue(),
                null,
                null,
                null,
                null);
        }

        XdmNode node = (XdmNode)item;
        XPathItemKind kind = (XPathItemKind)(int)node.NodeKind;
        int? line = null;
        int? column = null;
        if (node.Handle.Tree.TryGetPosition(node.Handle, out int l, out int c))
        {
            line = l;
            column = c;
        }

        return new XPathResultItem(kind, Label(node, kind), node.GetStringValue(), Serialize(node, kind), node, line, column);
    }

    private static string Label(XdmNode node, XPathItemKind kind)
    {
        string name = node.NodeName?.ToString() ?? string.Empty;
        return kind switch
        {
            XPathItemKind.Document => "document-node()",
            XPathItemKind.Element => "element(" + name + ")",
            XPathItemKind.Attribute => "attribute(" + name + ")",
            XPathItemKind.Text => "text()",
            XPathItemKind.Comment => "comment()",
            XPathItemKind.ProcessingInstruction => "processing-instruction(" + name + ")",
            _ => "namespace-node(" + name + ")",
        };
    }

    // Documents and elements go through the XML emitter; the other kinds have no element to write and use their lexical form.
    private static string Serialize(XdmNode node, XPathItemKind kind)
    {
        string name = node.NodeName?.ToString() ?? string.Empty;
        string value = node.GetStringValue();
        switch (kind)
        {
            case XPathItemKind.Attribute:
                return name + "=\"" + EscapeAttribute(value) + "\"";
            case XPathItemKind.Namespace:
                return (name.Length == 0 ? "xmlns" : "xmlns:" + name) + "=\"" + EscapeAttribute(value) + "\"";
            case XPathItemKind.Text:
                return value;
            case XPathItemKind.Comment:
                return "<!--" + value + "-->";
            case XPathItemKind.ProcessingInstruction:
                return value.Length == 0 ? "<?" + name + "?>" : "<?" + name + " " + value + "?>";
        }

        using StringWriter text = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        using (XmlEmitter emitter = new XmlEmitter(
            text,
            node.Handle.Tree.NamePool,
            new XmlEmitterOptions { Indent = true, OmitXmlDeclaration = true }))
        {
            emitter.StartDocument();
            emitter.Append(node);
            emitter.EndDocument();
        }

        return text.ToString();
    }

    private static string EscapeAttribute(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;");
}
