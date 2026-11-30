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

    [Test]
    public void Key_PatternMatchingAttributes_IndexesTheAttributes()
    {
        // Arrange
        // XSLT 2.0 §16.3: a key may match attribute nodes.
        string xsl = $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}'><xsl:key name='k' match='@*' use='name(..)'/>"
            + "<xsl:template match='/'><xsl:value-of select=\"key('k','b')/name()\"/></xsl:template></xsl:stylesheet>";

        // Act
        string result = Transform(xsl, "<a x='1'><b y='2' z='3'/></a>", wrap: false);

        // Assert
        Assert.That(result, Is.EqualTo("y z"));
    }

    [Test]
    public void ConstructedElement_AttributesWithOnePrefixForTwoNamespaces_GetDistinctLexicalNames()
    {
        // Arrange
        // XSLT 2.0 §5.7.3: namespace fixup gives the second attribute a prefix of its own.
        string body = "<xsl:variable name='e'><e><xsl:copy-of select='/in/*/@*'/></e></xsl:variable><xsl:value-of select='count(distinct-values($e//@*/name())), count(distinct-values($e//@*/namespace-uri()))' separator=','/>";

        // Act
        string result = Transform(body, "<in><a xmlns:p='urn:1' p:x='1'/><b xmlns:p='urn:2' p:y='2'/></in>");

        // Assert
        Assert.That(result, Is.EqualTo("2,2"));
    }

    [TestCase("number('a') lt 9", "false")]
    [TestCase("number('a') le 9", "false")]
    [TestCase("number('a') ge 9", "false")]
    [TestCase("number('a') ne 9", "true")]
    [TestCase("/doc/b[number(@s) lt 9]/@s/string()", "8")]
    public void ValueComparison_WithNaN_IsFalse(string expression, string expected)
    {
        // Arrange
        string body = "<xsl:value-of select=\"" + expression + "\"/>";

        // Act
        string result = Transform(body, "<doc><b s='8'/><b s='a'/></doc>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("<xsl:variable name='v'><e><xsl:sequence select='1,2'/></e></xsl:variable><xsl:value-of select='$v'/>", "1 2")]
    [TestCase("<xsl:variable name='v'><xsl:sequence select='1,2'/></xsl:variable><xsl:value-of select='$v'/>", "1 2")]
    [TestCase("<xsl:comment><xsl:document><xsl:sequence select='1,2'/></xsl:document></xsl:comment>", "<!--1 2-->")]
    [TestCase("<xsl:comment><xsl:document><xsl:sequence select=\"'a','b'\"/><xsl:text>c</xsl:text><xsl:sequence select='3,4'/></xsl:document></xsl:comment>", "<!--a bc3 4-->")]
    public void ConstructedContent_AdjacentAtomicValues_AreSeparatedBySpaces(string body, string expected)
    {
        // Arrange
        // XSLT 2.0 §5.7.1: adjacent atomic values in the content of a constructed node are joined with a space.

        // Act
        string result = Transform(body);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void NamespaceAxis_UndeclaredDefaultNamespace_MasksTheInheritedOne()
    {
        // Arrange
        // XDM §6.4: xmlns="" leaves the element without a default-namespace node, whatever its ancestors declare.
        string body = "<xsl:value-of select=\"count(//*[local-name() = 'b']/namespace::*), count(/*/namespace::*), count(//*[local-name() = 'b']/namespace::*[name() = ''])\" separator=','/>";

        // Act
        string result = Transform(body, "<a xmlns='urn:d' xmlns:p='urn:p'><b xmlns=''/></a>");

        // Assert
        Assert.That(result, Is.EqualTo("2,3,0"));
    }

    [TestCase("/a//b/c", "ok")]
    [TestCase("/a/b/c", "no")]
    [TestCase("a//b/c", "ok")]
    public void Pattern_DescendantStep_TriesEveryMatchingAncestor(string pattern, string expected)
    {
        // Arrange
        // XSLT 2.0 §5.5.3: in a/b//c the nearest b ancestor need not be the one that is a child of a.
        string xsl = $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}'>"
            + $"<xsl:template match='/'><xsl:apply-templates select='//c'/></xsl:template><xsl:template match='{pattern}'>ok</xsl:template><xsl:template match='c'>no</xsl:template></xsl:stylesheet>";

        // Act
        string result = Transform(xsl, "<a><b><x><b><c/></b></x></b></a>", wrap: false);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    private static string Transform(string body, string input = "<doc>foo<a>x</a><b>y</b></doc>", bool wrap = true)
    {
        string xsl = wrap ? $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}'><xsl:template match='/'>{body}</xsl:template></xsl:stylesheet>" : body;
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
