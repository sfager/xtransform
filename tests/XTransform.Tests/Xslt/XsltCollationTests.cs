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

/// <summary>P4-05: collations (XSLT 2.0 §3.5, §13.1.3, §14.2, §16.3; F&amp;O §7.3).</summary>
[TestFixture]
internal sealed class XsltCollationTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";
    private const string CaseBlind = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    [TestCase(Codepoint, true)]
    [TestCase(CaseBlind, true)]
    [TestCase("  " + CaseBlind + "  ", true)]
    [TestCase("http://www.w3.org/2013/collation/UCA", true)]
    [TestCase("http://www.w3.org/2013/collation/UCA?lang=de;strength=primary", true)]
    [TestCase("http://www.w3.org/2013/collation/UCA?strength=bogus", false)]
    [TestCase("http://www.w3.org/2013/collation/UCA?nosuch=1", false)]
    [TestCase("http://example.com/unknown", false)]
    [TestCase("", false)]
    public void TryGet_Uri_RecognisedOrNot(string uri, bool expected)
    {
        // Arrange

        // Act
        bool found = XdmCollation.TryGet(uri, out _);

        // Assert
        Assert.That(found, Is.EqualTo(expected));
    }

    [Test]
    public void Compare_Codepoint_OrdersByCodePointNotUtf16Unit()
    {
        // Arrange: U+FF5E is above the surrogate range in UTF-16 order but below U+10000 as a code point.
        string bmp = "～";
        string supplementary = char.ConvertFromUtf32(0x10000);

        // Act
        int result = XdmCollation.Codepoint.Compare(bmp, supplementary);

        // Assert
        Assert.That(result, Is.LessThan(0));
    }

    [TestCase("Apple", "aPPLE", 0)]
    [TestCase("apple", "Banana", -1)]
    [TestCase("b", "A", 1)]
    public void Compare_HtmlCaseBlind_IgnoresAsciiCase(string a, string b, int expectedSign)
    {
        // Arrange
        XdmCollation.TryGet(CaseBlind, out XdmCollation collation);

        // Act
        int result = Math.Sign(collation.Compare(a, b));

        // Assert
        Assert.That(result, Is.EqualTo(expectedSign));
    }

    [Test]
    public void GetKey_HtmlCaseBlind_IsEqualForStringsThatCompareEqual()
    {
        // Arrange
        XdmCollation.TryGet(CaseBlind, out XdmCollation collation);

        // Act
        string a = collation.GetKey("Hello");
        string b = collation.GetKey("hELLO");

        // Assert
        Assert.That(a, Is.EqualTo(b));
    }

    [TestCase("primary", "e", "É", true)]
    [TestCase("secondary", "e", "E", true)]
    [TestCase("secondary", "e", "é", false)]
    [TestCase("tertiary", "e", "E", false)]
    public void Equal_Uca_StrengthDecidesWhatIsSignificant(string strength, string a, string b, bool expected)
    {
        // Arrange
        XdmCollation.TryGet("http://www.w3.org/2013/collation/UCA?strength=" + strength, out XdmCollation collation);

        // Act
        bool equal = collation.Equal(a, b);

        // Assert
        Assert.That(equal, Is.EqualTo(expected));
    }

    [TestCase("Hello World", "WORLD", true, "Hello ", "")]
    [TestCase("Hello World", "xyz", false, "", "")]
    public void TryFind_HtmlCaseBlind_FindsTheSubstring(string value, string sub, bool found, string before, string after)
    {
        // Arrange
        XdmCollation.TryGet(CaseBlind, out XdmCollation collation);

        // Act
        bool result = collation.TryFind(value, sub, out int start, out int length);

        // Assert
        Assert.That(result, Is.EqualTo(found));
        if (found)
        {
            Assert.That(value.Substring(0, start), Is.EqualTo(before));
            Assert.That(value.Substring(start + length), Is.EqualTo(after));
        }
    }

    [Test]
    public void Sort_CollationAttribute_OrdersCaseBlind()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:for-each select='doc/w'><xsl:sort select='.' collation='" + CaseBlind + "'/><xsl:value-of select='.'/></xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><w>b</w><w>A</w><w>c</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("Abc"));
    }

    [Test]
    public void Sort_NoCollation_UsesCodepointOrder()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:for-each select='doc/w'><xsl:sort select='.'/><xsl:value-of select='.'/></xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><w>b</w><w>A</w><w>c</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("Abc"));
    }

    [Test]
    public void Sort_DefaultCollation_AppliesWhenTheSortHasNone()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/' default-collation='" + CaseBlind + "'><xsl:for-each select='doc/w'><xsl:sort select='.'/><xsl:value-of select='.'/></xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><w>B</w><w>a</w><w>C</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("aBC"));
    }

    [Test]
    public void Sort_UnsupportedCollation_IsXTDE1035()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:for-each select='doc/w'><xsl:sort select='.' collation='http://example.com/none'/></xsl:for-each></xsl:template>");

        // Act
        string result = Run(xsl, "<doc><w>b</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("XTDE1035"));
    }

    [Test]
    public void ForEachGroup_CollationAttribute_GroupsCaseBlind()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:for-each-group select='doc/w' group-by='.' collation='" + CaseBlind + "'>" +
            "<g n='{count(current-group())}'/></xsl:for-each-group></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><w>a</w><w>A</w><w>b</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("<g n=\"2\" /><g n=\"1\" />"));
    }

    [Test]
    public void Key_CollationAttribute_MatchesCaseBlind()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:key name='k' match='w' use='.' collation='" + CaseBlind + "'/>" +
            "<xsl:template match='/'><xsl:value-of select=\"count(key('k', 'HELLO'))\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><w>hello</w><w>Hello</w><w>x</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("2"));
    }

    [Test]
    public void Key_DeclarationsWithDifferentCollations_AreXTSE1220()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:key name='k' match='a' use='.'/><xsl:key name='k' match='b' use='.' collation='" + CaseBlind + "'/><xsl:template match='/'/>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("XTSE1220"));
    }

    [TestCase("compare('a', 'A') = 0", "true")]
    [TestCase("contains('Hello', 'ELL')", "true")]
    [TestCase("starts-with('Hello', 'hE')", "true")]
    [TestCase("ends-with('Hello', 'LO')", "true")]
    [TestCase("substring-before('Hello World', 'WOR')", "Hello ")]
    [TestCase("substring-after('Hello World', 'O W')", "orld")]
    [TestCase("'abc' = 'ABC'", "true")]
    [TestCase("'abc' eq 'ABC'", "true")]
    [TestCase("count(distinct-values(('a', 'A', 'b')))", "2")]
    [TestCase("index-of(('x', 'A', 'a'), 'a')", "2 3")]
    [TestCase("max(('a', 'B'))", "B")]
    [TestCase("deep-equal(('a', 'b'), ('A', 'B'))", "true")]
    public void DefaultCollation_AppliesToFunctionsAndComparisons(string expression, string expected)
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/' default-collation='" + CaseBlind + "'><xsl:value-of select=\"" + expression + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("compare('a', 'A') = 0", "false")]
    [TestCase("'abc' = 'ABC'", "false")]
    [TestCase("count(distinct-values(('a', 'A', 'b')))", "3")]
    public void NoDefaultCollation_UsesCodepointOrder(string expression, string expected)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"" + expression + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ExplicitCollationArgument_WinsOverTheDefault()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/' default-collation='" + CaseBlind + "'><xsl:value-of select=\"compare('a', 'A', '" + Codepoint + "') ne 0\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("true"));
    }

    [Test]
    public void ExplicitCollationArgument_Unknown_IsFOCH0002()
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"compare('a', 'b', 'http://example.com/none')\"/></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("FOCH0002"));
    }

    [TestCase(CaseBlind, CaseBlind)]
    [TestCase("http://example.com/none " + CaseBlind, CaseBlind)]
    [TestCase("http://example.com/none", "XTSE0125")]
    public void DefaultCollationFunction_ReturnsTheFirstRecognisedUri(string list, string expected)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/' default-collation='" + list + "'><xsl:value-of select='default-collation()'/></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert (a list with no recognised URI is the static error XTSE0125)
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void DefaultCollation_InheritsAndCanBeOverridden()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/' default-collation='" + CaseBlind + "'>" +
            "<a><xsl:value-of select=\"'x' = 'X'\"/></a>" +
            "<b xsl:default-collation='" + Codepoint + "'><xsl:value-of select=\"'x' = 'X'\"/></b>" +
            "</xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("<a>true</a><b>false</b>"));
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private static string Wrap(string body) =>
        $"<xsl:stylesheet version='2.0' xmlns:xsl='{XsltNs}'>{body}</xsl:stylesheet>";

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
