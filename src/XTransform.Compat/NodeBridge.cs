using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;
using XTransform.Xdm;

namespace XTransform.Compat;

/// <summary>
/// Converts between the engine's nodes and the .NET <see cref="XPathNavigator"/> model, using only the public API: a node is written
/// out as XML text by walking it, and XML is read into a node by a tiny identity stylesheet. The conversion copies the node, so the
/// copy loses its identity and its context.
/// </summary>
internal static class NodeBridge
{
    private const string XslNamespace = "http://www.w3.org/1999/XSL/Transform";

    private static readonly Lazy<XsltExecutable> s_reader = new Lazy<XsltExecutable>(() =>
        new XsltCompiler().Compile(new StringReader(
            "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + XslNamespace + "\">"
            + "<xsl:template match=\"/\"><xsl:copy-of select=\".\"/></xsl:template></xsl:stylesheet>")));

    // DTDs are never processed here: the text comes from this class's own writer.
    private static XPathDocument CreateDocument(string xml)
    {
        using XmlReader reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return new XPathDocument(reader);
    }

    /// <summary>The XML text of an element or document node.</summary>
    public static string Serialize(XdmNode node)
    {
        StringWriter text = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        using (XmlWriter writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true, ConformanceLevel = ConformanceLevel.Fragment, CloseOutput = false }))
        {
            Write(node, writer);
        }

        return text.ToString();
    }

    private static void Write(XdmNode node, XmlWriter writer)
    {
        switch (node.NodeKind)
        {
            case XdmNodeKind.Document:
                foreach (XdmNode child in node.Axis(Axis.Child))
                {
                    Write(child, writer);
                }

                break;
            case XdmNodeKind.Element:
            {
                QName name = node.NodeName!.Value;
                writer.WriteStartElement(name.Prefix, name.LocalName, name.NamespaceUri);
                foreach (XdmNode attribute in node.Axis(Axis.Attribute))
                {
                    QName attributeName = attribute.NodeName!.Value;
                    writer.WriteAttributeString(attributeName.Prefix, attributeName.LocalName, attributeName.NamespaceUri, attribute.GetStringValue());
                }

                foreach (XdmNode child in node.Axis(Axis.Child))
                {
                    Write(child, writer);
                }

                writer.WriteEndElement();
                break;
            }

            case XdmNodeKind.Text:
                writer.WriteString(node.GetStringValue());
                break;
            case XdmNodeKind.Comment:
                writer.WriteComment(node.GetStringValue());
                break;
            case XdmNodeKind.ProcessingInstruction:
                writer.WriteProcessingInstruction(node.NodeName!.Value.LocalName, node.GetStringValue());
                break;
        }
    }

    /// <summary>Reads a document or an element, with the content under it, into a new document node.</summary>
    public static XdmNode Parse(XmlReader reader)
    {
        XdmSequence result = s_reader.Value.CreateTransformer().TransformToSequence(reader);
        foreach (XdmItem item in result)
        {
            if (item is XdmNode node)
            {
                return node;
            }
        }

        throw new InvalidOperationException("The XML could not be read as a node");
    }

    /// <summary>A node as an <see cref="XPathNavigator"/> positioned on it.</summary>
    public static XPathNavigator ToNavigator(XdmNode node)
    {
        switch (node.NodeKind)
        {
            case XdmNodeKind.Document:
                return CreateDocument(Serialize(node)).CreateNavigator();
            case XdmNodeKind.Element:
            {
                XPathNavigator element = CreateDocument(Serialize(node)).CreateNavigator();
                element.MoveToFirstChild();
                return element;
            }

            default:
            {
                // An attribute, text, comment or processing instruction: held by a wrapper element and positioned on the node.
                XElement wrapper = new XElement("v");
                switch (node.NodeKind)
                {
                    case XdmNodeKind.Attribute:
                        QName name = node.NodeName!.Value;
                        wrapper.Add(new XAttribute(XName.Get(name.LocalName, name.NamespaceUri), node.GetStringValue()));
                        break;
                    case XdmNodeKind.Comment:
                        wrapper.Add(new XComment(node.GetStringValue()));
                        break;
                    case XdmNodeKind.ProcessingInstruction:
                        wrapper.Add(new XProcessingInstruction(node.NodeName!.Value.LocalName, node.GetStringValue()));
                        break;
                    default:
                        wrapper.Add(new XText(node.GetStringValue()));
                        break;
                }

                XPathNavigator nav = CreateDocument(wrapper.ToString()).CreateNavigator();
                nav.MoveToFirstChild();
                if (node.NodeKind == XdmNodeKind.Attribute)
                {
                    nav.MoveToFirstAttribute();
                }
                else
                {
                    nav.MoveToFirstChild();
                }

                return nav;
            }
        }
    }

    /// <summary>The node a navigator is on. Element and root navigators give a copy of the subtree; any other node gives its string value.</summary>
    public static XdmItem FromNavigator(XPathNavigator navigator)
    {
        switch (navigator.NodeType)
        {
            case XPathNodeType.Root:
            case XPathNodeType.Element:
                return Parse(navigator.ReadSubtree());
            default:
                return XdmAtomicValue.String(navigator.Value);
        }
    }

    /// <summary>The nodes of a sequence as an iterator over navigators (the .NET form of a node-set).</summary>
    public static XPathNodeIterator ToIterator(XdmSequence sequence)
    {
        List<XPathNavigator> items = new List<XPathNavigator>();
        foreach (XdmItem item in sequence)
        {
            if (item is XdmNode node)
            {
                items.Add(ToNavigator(node));
            }
        }

        return new NavigatorListIterator(items, -1);
    }

    private sealed class NavigatorListIterator : XPathNodeIterator
    {
        private readonly List<XPathNavigator> _items;
        private int _index;

        public NavigatorListIterator(List<XPathNavigator> items, int index)
        {
            _items = items;
            _index = index;
        }

        public override XPathNavigator? Current => _index >= 0 && _index < _items.Count ? _items[_index] : null;

        public override int CurrentPosition => _index + 1;

        public override int Count => _items.Count;

        public override XPathNodeIterator Clone() => new NavigatorListIterator(_items, _index);

        public override bool MoveNext()
        {
            if (_index + 1 >= _items.Count)
            {
                return false;
            }

            _index++;
            return true;
        }
    }
}
