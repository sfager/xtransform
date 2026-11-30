using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using NUnit.Framework;
using XTransform.Serialization;
using XTransform.Xdm;
using XTransform.Xslt;

namespace XTransform.Tests.Xslt;

/// <summary>XSLT 2.0 §5.7.2: simple content atomizes and joins the items; adjacent text nodes are merged first.</summary>
[TestFixture]
internal sealed class XsltSimpleContentTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [Test]
    public void ValueOf_AdjacentTextNodesInContent_AreMergedBeforeTheSeparator()
    {
        // Arrange
        string body = "<xsl:value-of separator='*'><xsl:sequence select='1 to 2'/><xsl:text>a</xsl:text><xsl:text>b</xsl:text><xsl:sequence select='3'/></xsl:value-of>";

        // Act
        string result = Transform(body);

        // Assert
        Assert.That(result, Is.EqualTo("1*2*ab*3"));
    }

    [Test]
    public void Comment_NodesInContent_AreJoinedWithASingleSpace()
    {
        // Arrange
        string body = "<xsl:comment><xsl:copy-of select='/doc/node()'/></xsl:comment>";

        // Act
        string result = Transform(body);

        // Assert
        Assert.That(result, Is.EqualTo("<!--foo x y-->"));
    }

    [Test]
    public void ProcessingInstruction_NodesInContent_AreJoinedWithASingleSpace()
    {
        // Arrange
        string body = "<xsl:processing-instruction name='p'><xsl:copy-of select='/doc/node()'/></xsl:processing-instruction>";

        // Act
        string result = Transform(body);

        // Assert
        Assert.That(result, Is.EqualTo("<?p foo x y?>"));
    }

    [Test]
    public void Comment_TextNodesFromSeveralInstructions_AreNotSeparated()
    {
        // Arrange
        string body = "<xsl:comment><xsl:text>a</xsl:text><xsl:value-of select='1'/>b</xsl:comment>";

        // Act
        string result = Transform(body);

        // Assert
        Assert.That(result, Is.EqualTo("<!--a1b-->"));
    }

    [Test]
    public void NamespaceAxis_InheritedDeclaration_IsADistinctNodeForEachElement()
    {
        // Arrange
        // XDM §6.4: each element has its own namespace nodes, even for a declaration it inherits.
        string body = "<xsl:value-of select=\"count(//*/namespace::*[. = 'urn:x']), count(//*/namespace::*[. = 'urn:x'][parent::b]), count(distinct-values(//*/namespace::p/generate-id(.)))\" separator=','/>";

        // Act
        string result = Transform(body, "<a xmlns:p='urn:x'><b/><c/></a>");

        // Assert
        Assert.That(result, Is.EqualTo("3,1,3"));
    }

    private static string Transform(string body, string input = "<doc>foo<a>x</a><b>y</b></doc>")
    {
        string xsl = $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}'><xsl:template match='/'>{body}</xsl:template></xsl:stylesheet>";
        InMemoryResolver resolver = new InMemoryResolver();
        resolver.Add("s.xsl", xsl);
        StylesheetAssembly asm = StylesheetLinker.Link(new Uri("file:///suite/s.xsl"), resolver);
        CompiledStylesheet compiled = StylesheetCompiler.Compile(asm);

        NamePool pool = new NamePool();
        using StringReader sr = new StringReader(input);
        using XmlReader reader = XmlReader.Create(sr);
        TinyTree tree = TinyTreeBuilder.Load(reader, pool);
        XdmNode doc = new XdmNode(NodeHandle.ForNode(tree, 0));

        StringBuilder sb = new StringBuilder();
        XmlWriterSettings settings = new XmlWriterSettings { OmitXmlDeclaration = true, ConformanceLevel = ConformanceLevel.Fragment };
        using XmlWriter writer = XmlWriter.Create(sb, settings);
        using XmlWriterReceiver sink = new XmlWriterReceiver(writer, pool);
        XsltRunner.Transform(compiled, doc, sink, pool);
        writer.Flush();
        return sb.ToString();
    }

    private sealed class InMemoryResolver : IResourceResolver
    {
        private readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.Ordinal);

        public void Add(string name, string xml) => _map[name] = xml;

        public Stream? Open(Uri uri)
        {
            const string prefix = "file:///suite/";
            string s = uri.OriginalString;
            if (!s.StartsWith(prefix, StringComparison.Ordinal))
            {
                return null;
            }

            return _map.TryGetValue(s.Substring(prefix.Length), out string? xml)
                ? new MemoryStream(Encoding.UTF8.GetBytes(xml))
                : null;
        }
    }
}
