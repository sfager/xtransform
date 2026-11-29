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

/// <summary>P4-01: the two categories the Unicode 9.0 stress tests use that XSD 1.0 does not define, LC (cased letter) and Cs (surrogate).</summary>
[TestFixture]
internal sealed class XsltRegexCategoryTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [TestCase(@"matches('A', '\p{LC}')", "true")]
    [TestCase(@"matches('a', '\p{LC}')", "true")]
    [TestCase("matches('ǅ', '\\p{LC}')", "true")]
    [TestCase(@"matches('1', '\p{LC}')", "false")]
    [TestCase("matches('ʰ', '\\p{LC}')", "false")]
    [TestCase("matches('一', '\\p{LC}')", "false")]
    [TestCase(@"matches('A', '\P{LC}')", "false")]
    [TestCase(@"matches('1', '\P{LC}')", "true")]
    [TestCase("matches('ʰ', '\\P{LC}')", "true")]
    [TestCase("matches('一', '[\\P{LC}]')", "true")]
    [TestCase(@"matches('x', '\p{Cs}')", "false")]
    [TestCase(@"matches('x', '\P{Cs}')", "true")]
    [TestCase(@"matches('x', '\p{C}')", "false")]
    [TestCase(@"matches(codepoints-to-string(65536), '\p{LC}')", "false")]
    [TestCase(@"matches(codepoints-to-string(66560), '\p{LC}')", "true")]
    [TestCase(@"matches(codepoints-to-string(66560), '\P{LC}')", "false")]
    // The categories are Unicode 9.0 on every runtime: U+20BF (bitcoin sign) arrived in Unicode 10, U+20BE (lari) in 8.
    [TestCase(@"matches(codepoints-to-string(8383), '\p{Cn}')", "true")]
    [TestCase(@"matches(codepoints-to-string(8383), '\p{Sc}')", "false")]
    [TestCase(@"matches(codepoints-to-string(8382), '\p{Sc}')", "true")]
    [TestCase(@"matches(codepoints-to-string(129488), '\P{So}')", "true")]
    [TestCase(@"matches(codepoints-to-string(129488), '[\p{Cn}]')", "true")]
    [TestCase(@"matches(codepoints-to-string(128512), '\p{So}')", "true")]
    [TestCase(@"matches('a', '\p{L}')", "true")]
    [TestCase(@"matches(codepoints-to-string(918000), '\p{Cn}')", "true")]
    public void Category_LCAndCs_BehaveAsTheUnicodeClasses(string expression, string expected)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"" + expression + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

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
