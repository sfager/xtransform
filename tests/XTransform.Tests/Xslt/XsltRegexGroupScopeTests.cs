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

/// <summary>XSLT 2.0 §15.2: regex-group() is empty inside a stylesheet function and inside a pattern called from xsl:matching-substring.</summary>
[TestFixture]
internal sealed class XsltRegexGroupScopeTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [Test]
    public void RegexGroup_InsideMatchingSubstring_ReturnsTheGroup()
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:analyze-string select=\"'abc'\" regex='(b)'><xsl:matching-substring>[<xsl:value-of select='regex-group(1)'/>]</xsl:matching-substring></xsl:analyze-string></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("[b]"));
    }

    [Test]
    public void RegexGroup_InsideStylesheetFunction_IsEmpty()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:function name='f:g' xmlns:f='urn:f'><xsl:sequence select='string(regex-group(1))'/></xsl:function>"
            + "<xsl:template match='/' xmlns:f='urn:f'><xsl:analyze-string select=\"'abc'\" regex='(b)'><xsl:matching-substring>[<xsl:value-of select='f:g()'/>|<xsl:value-of select='regex-group(1)'/>]</xsl:matching-substring></xsl:analyze-string></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("[|b]"));
    }

    [Test]
    public void RegexGroup_InsideAPattern_IsEmpty()
    {
        // Arrange
        // Were regex-group(1) visible in the pattern it would be 'q', the second item would start a group, and the result would be (x)(y).
        string xsl = Wrap(
            "<xsl:variable name='d' select='/'/><xsl:template match='/'><xsl:analyze-string select=\"'aqc'\" regex='(q)'><xsl:matching-substring>"
            + "<xsl:for-each-group select='$d/doc/item' group-starting-with=\"item[@a = string(regex-group(1))]\">(<xsl:value-of select='current-group()' separator=''/>)</xsl:for-each-group>"
            + "</xsl:matching-substring></xsl:analyze-string></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><item a='p'>x</item><item a='q'>y</item></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("(xy)"));
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private static string Wrap(string body) =>
        $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}' xmlns:xs='http://www.w3.org/2001/XMLSchema'>{body}</xsl:stylesheet>";

    private static string Transform(string xsl, string input)
    {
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
