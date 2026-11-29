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

/// <summary>XPath 2.0 §3.2: when every result of a path step is a node, the step's result is in document order without duplicates.</summary>
[TestFixture]
internal sealed class XsltPathOrderTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [TestCase("doc/(item[3], item[1], item[3])/string(@v)", "1 3")]
    [TestCase("doc/(if (true()) then (item[2], item[1]) else ())/string(@v)", "1 2")]
    [TestCase("doc/item[2]/string(@v)", "2")]
    public void Path_StepYieldingNodes_IsInDocumentOrderWithoutDuplicates(string path, string expected)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"" + path + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><item v='1'/><item v='2'/><item v='3'/></doc>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("string-join(doc/a/@x/following::*/name(), ',')", "b,c")]
    [TestCase("string-join(doc/a/@x/preceding::*/name(), ',')", "")]
    [TestCase("string-join(doc/c/@y/preceding::*/name(), ',')", "a,b")]
    public void FollowingAndPreceding_FromAnAttribute_IncludeTheContentOfItsElement(string path, string expected)
    {
        // Arrange
        // XPath 2.0 §3.2.1.1: an attribute comes before its element's children in document order.
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"" + path + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><a x='1'><b/></a><c y='2'/></doc>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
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
