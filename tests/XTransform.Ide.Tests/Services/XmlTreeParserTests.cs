using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class XmlTreeParserTests
{
    private const string Doc = "<inv xmlns=\"urn:i\" xmlns:x=\"urn:x\">\n  <item id=\"a\"/>\n  <item id=\"b\"><x:note>n</x:note>text<!--c--><?pi d?></item>\n  <other/>\n</inv>";

    [Test]
    public void Parse_WellFormed_ReturnsDocumentWithLineInfo()
    {
        // Arrange / Act
        XDocument? document = XmlTreeParser.Parse(Doc);

        // Assert
        Assert.That(document, Is.Not.Null);
        System.Xml.IXmlLineInfo info = document!.Root!.Elements().Skip(1).First();
        Assert.That(info.LineNumber, Is.EqualTo(3));
    }

    [Test]
    public void Parse_NotWellFormed_ReturnsNull()
    {
        // Arrange / Act / Assert
        Assert.That(XmlTreeParser.Parse("<a><b></a>"), Is.Null);
    }

    [TestCase("/inv", "/*:inv")]
    [TestCase("/inv/item[2]", "/*:inv/*:item[2]")]
    [TestCase("/inv/other", "/*:inv/*:other")]
    public void PathOf_NamespacedElements_UsesWildcardPrefixWithIndexOnlyWhenNeeded(string unused, string expected)
    {
        // Arrange
        XDocument document = XmlTreeParser.Parse(Doc)!;
        XElement target = unused switch
        {
            "/inv" => document.Root!,
            "/inv/item[2]" => document.Root!.Elements().ElementAt(1),
            _ => document.Root!.Elements().Last(),
        };

        // Act / Assert
        Assert.That(XmlTreeParser.PathOf(target), Is.EqualTo(expected));
    }

    [Test]
    public void PathOf_NoNamespace_UsesPlainNamesAndAttributesAndKindTests()
    {
        // Arrange
        XDocument document = XmlTreeParser.Parse("<a><b id=\"1\"/><b>t<!--c--><?p d?></b></a>")!;
        XElement second = document.Root!.Elements().Last();

        // Act / Assert
        Assert.That(XmlTreeParser.PathOf(second), Is.EqualTo("/a/b[2]"));
        Assert.That(XmlTreeParser.PathOf(document.Root.Elements().First().Attribute("id")!), Is.EqualTo("/a/b[1]/@id"));
        Assert.That(XmlTreeParser.PathOf(second.Nodes().OfType<XText>().First()), Is.EqualTo("/a/b[2]/text()"));
        Assert.That(XmlTreeParser.PathOf(second.Nodes().OfType<XComment>().First()), Is.EqualTo("/a/b[2]/comment()"));
        Assert.That(XmlTreeParser.PathOf(second.Nodes().OfType<XProcessingInstruction>().First()), Is.EqualTo("/a/b[2]/processing-instruction(p)"));
        Assert.That(XmlTreeParser.PathOf(document), Is.EqualTo("/"));
    }

    [Test]
    public void PathOf_PathsRoundTripThroughTheRealXPathEngine()
    {
        // Arrange: every node's path, evaluated by the engine, must select exactly that node (by line and column)
        XDocument document = XmlTreeParser.Parse(Doc)!;

        foreach (XObject node in document.DescendantNodes().Cast<XObject>().Concat(document.Descendants().SelectMany(e => e.Attributes().Where(a => !a.IsNamespaceDeclaration))))
        {
            // Act
            XPathResult result = XPathExpression.Compile(XmlTreeParser.PathOf(node), new XPathEvaluatorOptions { RecordSourcePositions = true })
                .Evaluate(System.Xml.XmlReader.Create(new System.IO.StringReader(Doc)));

            // Assert
            System.Xml.IXmlLineInfo info = node;
            Assert.That(result, Has.Count.EqualTo(1), XmlTreeParser.PathOf(node));
            Assert.That((result[0].Line, result[0].Column), Is.EqualTo((info.LineNumber, info.LinePosition)), XmlTreeParser.PathOf(node));
        }
    }
}
