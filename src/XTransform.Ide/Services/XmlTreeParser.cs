using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace XTransform.Ide.Services;

/// <summary>Parses text into the document the XML tree shows, with line and column on every node.</summary>
internal static class XmlTreeParser
{
    /// <summary>Parses the text.</summary>
    /// <param name="text">The XML.</param>
    /// <returns>The document, or <see langword="null"/> when the text is not well-formed.</returns>
    public static XDocument? Parse(string text)
    {
        try
        {
            using StringReader reader = new StringReader(text);
            // The editor's checker settings: the internal DTD subset is read, nothing external, entity expansion capped.
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null, MaxCharactersFromEntities = 10_000_000 };
            using XmlReader xml = XmlReader.Create(reader, settings);
            return XDocument.Load(xml, LoadOptions.SetLineInfo);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>The XPath of a node: an absolute path that needs no namespace bindings.</summary>
    /// <param name="node">An element, attribute, text, comment or processing instruction.</param>
    /// <returns>For example <c>/inv/*:item[2]/@id</c>; <c>/</c> for the document.</returns>
    public static string PathOf(XObject node)
    {
        if (node is XDocument)
        {
            return "/";
        }

        if (node is XAttribute attribute)
        {
            string name = attribute.Name.NamespaceName.Length == 0 ? attribute.Name.LocalName : "*:" + attribute.Name.LocalName;
            return (attribute.Parent is null ? string.Empty : PathOf(attribute.Parent)) + "/@" + name;
        }

        XNode child = (XNode)node;
        string step = StepOf(child);
        string parent = child.Parent is null ? string.Empty : PathOf(child.Parent);
        return parent + "/" + step;
    }

    private static string StepOf(XNode node)
    {
        string test;
        System.Collections.Generic.IEnumerable<XNode> siblings;
        XContainer? parent = node.Parent ?? (XContainer?)node.Document;
        switch (node)
        {
            case XElement element:
                bool namespaced = element.Name.NamespaceName.Length != 0;
                test = namespaced ? "*:" + element.Name.LocalName : element.Name.LocalName;
                // "*:name" matches any namespace, so its index counts every element of that local name; a plain name counts only those without one.
                siblings = parent is null
                    ? new XNode[] { element }
                    : parent.Elements().Where(e => e.Name.LocalName == element.Name.LocalName && (namespaced || e.Name.NamespaceName.Length == 0));
                break;
            case XComment:
                test = "comment()";
                siblings = parent is null ? new XNode[] { node } : parent.Nodes().OfType<XComment>();
                break;
            case XProcessingInstruction instruction:
                test = "processing-instruction(" + instruction.Target + ")";
                siblings = parent is null ? new XNode[] { node } : parent.Nodes().OfType<XProcessingInstruction>().Where(p => p.Target == instruction.Target);
                break;
            default:
                test = "text()";
                siblings = parent is null ? new XNode[] { node } : parent.Nodes().OfType<XText>();
                break;
        }

        // XLinq merges adjacent text, so text() positions match the data model's (comments split text nodes in both).
        int index = 0;
        int count = 0;
        foreach (XNode sibling in siblings)
        {
            count++;
            if (ReferenceEquals(sibling, node))
            {
                index = count;
            }
        }

        return count > 1 ? test + "[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]" : test;
    }
}
