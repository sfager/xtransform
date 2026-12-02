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

/// <summary>P4-13: system and environment functions (XSLT 2.0 §16.6, F&amp;O §8.1).</summary>
[TestFixture]
internal sealed class XsltSystemFunctionTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [TestCase("xs:string", true)]
    [TestCase("xs:integer", true)]
    [TestCase("xs:dayTimeDuration", true)]
    [TestCase("xs:anyAtomicType", true)]
    [TestCase("xs:untyped", true)]
    [TestCase("xs:int", false)]
    [TestCase("xs:NCName", false)]
    [TestCase("xs:ID", false)]
    [TestCase("xs:NOTATION", false)]
    [TestCase("xs:ENTITIES", false)]
    [TestCase("xs:unknownType", false)]
    public void TypeAvailable_BasicProcessor_KnowsPrimitiveAndXdmTypesOnly(string type, bool expected)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"type-available('" + type + "')\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected ? "true" : "false"));
    }

    [TestCase("'##some.uri', 'http://localhost/base/'")]
    [TestCase("'some.uri', 'http://localhost/base/##frag'")]
    [TestCase("'some.uri', 'not an absolute uri'")]
    [TestCase("'some.uri', '/html/base/'")]
    public void ResolveUri_InvalidRelativeOrBase_IsFORG0002(string arguments)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"resolve-uri(" + arguments + ")\"/></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("FORG0002"));
    }

    [Test]
    public void ResolveUri_ValidReference_ResolvesAgainstTheBase()
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"resolve-uri('x/y.xml#frag', 'http://localhost/base/a.xml')\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("http://localhost/base/x/y.xml#frag"));
    }

    [Test]
    public void SystemProperty_SupportsBackwardsCompatibility_IsYes()
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"system-property('xsl:supports-backwards-compatibility')\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("yes"));
    }

    [Test]
    public void UnparsedEntityUri_ResultType_IsAnyUri()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:value-of select=\"unparsed-entity-uri('pic') instance of xs:anyURI\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<!DOCTYPE doc [<!NOTATION gif SYSTEM 'gif'><!ENTITY pic SYSTEM 'pic.gif' NDATA gif>]><doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("true"));
    }

    [TestCase("<xsl:copy-of select='.'/>")]
    [TestCase("<xsl:copy/>")]
    public void UnparsedEntities_CopiedDocumentNode_StillAnswers(string copy)
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='p' as='document-node()'>" + copy + "</xsl:variable>" +
            "<xsl:for-each select='$p'><xsl:value-of select=\"ends-with(unparsed-entity-uri('pic'), 'pic.gif')\"/></xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<!DOCTYPE doc [<!NOTATION gif SYSTEM 'gif'><!ENTITY pic SYSTEM 'pic.gif' NDATA gif>]><doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("true"));
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private static string Wrap(string body) =>
        $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}' xmlns:xs='http://www.w3.org/2001/XMLSchema'>{body}</xsl:stylesheet>";

    private static string Run(string xsl, string input)
    {
        try
        {
            return Transform(xsl, input);
        }
        catch (XTransformException ex)
        {
            return ex.ErrorCode.LocalName;
        }
    }

    private static string Transform(string xsl, string input)
    {
        InMemoryResolver resolver = new InMemoryResolver();
        resolver.Add("s.xsl", xsl);
        StylesheetAssembly asm = StylesheetLinker.Link(new Uri("file:///suite/s.xsl"), resolver);
        CompiledStylesheet compiled = StylesheetCompiler.Compile(asm);

        NamePool pool = new NamePool();
        using StringReader sr = new StringReader(input);
        using XmlReader reader = XmlReader.Create(sr, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null });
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
