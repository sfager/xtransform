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

/// <summary>P4-27: the shortcuts taken for large sequences must give the answers the general algorithms give.</summary>
[TestFixture]
internal sealed class XsltLargeSequenceTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [TestCase("count((1 to 100)[. = $s])", "50")]
    [TestCase("count((1 to 100)[. = $s] )", "50")]
    [TestCase("count((1.0, 2.5, 4e0, 7)[. = $s])", "1")]
    [TestCase("count($s[. = (4, 8, 101)])", "2")]
    [TestCase("(5 = $s)", "false")]
    [TestCase("(xs:untypedAtomic('10') = $s)", "true")]
    [TestCase("(xs:untypedAtomic('11') = $s)", "false")]
    [TestCase("(xs:double('NaN') = $s)", "false")]
    [TestCase("(xs:decimal('2.5') = $s)", "false")]
    [TestCase("(xs:float('6') = $s)", "true")]
    public void Equals_AgainstALongIntegerVariable_MatchesTheGeneralComparison(string expression, string expected)
    {
        // Arrange: $s holds the 50 even numbers 2, 4, ..., 100.
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='s' select='for $i in 1 to 50 return $i * 2'/>" +
            "<xsl:value-of select=\"" + expression + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Equals_StringAgainstALongIntegerVariable_IsATypeError()
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='s' select='for $i in 1 to 50 return $i'/>" +
            "<xsl:value-of select=\"'a' = $s\"/></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("XPTY0004"));
    }

    [TestCase("'w7' = $s", "true")]
    [TestCase("'W7' = $s", "false")]
    [TestCase("doc/w[. = $s]/@id", "7")]
    [TestCase("xs:untypedAtomic('w3') = $s", "true")]
    public void Equals_AgainstALongStringVariable_MatchesTheGeneralComparison(string expression, string expected)
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='s' select=\"for $i in 1 to 40 return concat('w', $i)\"/>" +
            "<xsl:value-of select=\"" + expression + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><w id='7'>w7</w><w id='99'>zz</w></doc>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Equals_AgainstTheSameVariableChangingBetweenIterations_UsesTheCurrentValue()
    {
        // Arrange: each iteration binds a different sequence to $s.
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:for-each select='1 to 3'><xsl:variable name='n' select='.'/>" +
            "<xsl:variable name='s' select='for $i in 1 to 20 return $i * $n'/>" +
            "<xsl:value-of select=\"concat(string(6 = $s), ' ')\"/></xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("true true true "));
    }

    [TestCase("count(distinct-values((1, 1.0, xs:double('1'), 2, 'a', 'a', 'A')))", "4")]
    [TestCase("count(distinct-values((xs:double('NaN'), xs:double('NaN'), 1)))", "2")]
    [TestCase("count(distinct-values((xs:date('2020-01-01'), xs:date('2020-01-01'), xs:date('2020-01-02'))))", "2")]
    [TestCase("count(distinct-values((true(), true(), false())))", "2")]
    [TestCase("count(distinct-values((1, '1', xs:untypedAtomic('1'))))", "2")]
    [TestCase("count(distinct-values((0.1, xs:double('0.1'))))", "1")]
    [TestCase("string-join(distinct-values(('b', 'a', 'b', 'c', 'a')), ',')", "b,a,c")]
    public void DistinctValues_MixedTypes_KeepsTheFirstOfEachDistinctValue(string expression, string expected)
    {
        // Arrange
        string xsl = Wrap("<xsl:template match='/'><xsl:value-of select=\"" + expression + "\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    // XSLT 2.0 erratum E25: float = decimal and decimal = double, but float != double; an item joins the first group whose key it equals.
    [TestCase("xs:float('1.0'), xs:decimal('1.0000000000100000000001'), xs:double('1.00000000001')", "2")]
    [TestCase("xs:double('1.00000000001'), xs:float('1.0'), xs:decimal('1.0000000000100000000001'), xs:double('1.00000000001')", "2")]
    [TestCase("xs:decimal('1.0000000000100000000001'), xs:float('1.0'), xs:decimal('1.0000000000100000000001'), xs:double('1.00000000001')", "1")]
    [TestCase("1, 1.0, xs:double('1'), xs:float('1'), 2", "2")]
    [TestCase("xs:double('NaN'), xs:float('NaN'), 1", "2")]
    public void ForEachGroup_NumericKeysOfDifferentTypes_JoinTheFirstEqualGroup(string items, string expected)
    {
        // Arrange
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='g' as='element(g)*'><xsl:for-each-group select=\"" + items + "\" group-by='.'><g/></xsl:for-each-group></xsl:variable>" +
            "<xsl:value-of select='count($g)'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ForEachGroup_GroupAdjacentWithFloatAndDecimalKeys_UsesEqBetweenTheTypes()
    {
        // Arrange: the float and the decimal are eq (promoted to float), so they are one group; the double after them is not eq to the float.
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='g' as='element(g)*'><xsl:for-each-group select=\"xs:float('1.0'), xs:decimal('1.0000000000100000000001'), xs:double('1.00000000001')\" group-adjacent='.'><g/></xsl:for-each-group></xsl:variable>" +
            "<xsl:value-of select='count($g)'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("2"));
    }

    [Test]
    public void Pattern_PredicateRaisingADynamicError_DoesNotMatch()
    {
        // Arrange: "x" cannot be compared with a number, which is an error in an expression but a non-match in a pattern.
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:apply-templates select='doc/*'/></xsl:template>" +
            "<xsl:template match='*[. = 117]'>match;</xsl:template>" +
            "<xsl:template match='*'>other;</xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><a>117</a><b>x</b><c>5</c></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("match;other;other;"));
    }

    [Test]
    public void UnknownXsltInstruction_WithFallback_RunsTheFallback()
    {
        // Arrange: version 3.0 puts the stylesheet under forwards-compatible processing, where an unknown instruction is allowed.
        string xsl =
            "<xsl:stylesheet version='3.0' xmlns:xsl='" + XsltNs + "'><xsl:template match='/'>" +
            "<xsl:future-instruction><xsl:fallback>fallback</xsl:fallback></xsl:future-instruction></xsl:template></xsl:stylesheet>";

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("fallback"));
    }

    [Test]
    public void UnknownXsltInstruction_WithoutFallback_IsXTDE1450WhenEvaluated()
    {
        // Arrange
        string xsl =
            "<xsl:stylesheet version='3.0' xmlns:xsl='" + XsltNs + "'><xsl:template match='/'>" +
            "<xsl:future-instruction/></xsl:template></xsl:stylesheet>";

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("XTDE1450"));
    }

    [Test]
    public void UnknownXsltInstruction_NeverEvaluated_IsNotAnError()
    {
        // Arrange
        string xsl =
            "<xsl:stylesheet version='3.0' xmlns:xsl='" + XsltNs + "'><xsl:template match='/'>" +
            "<xsl:if test='false()'><xsl:future-instruction/></xsl:if>ok</xsl:template></xsl:stylesheet>";

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("ok"));
    }

    [TestCase("<ext:thing><xsl:fallback>fb</xsl:fallback></ext:thing>", "fb")]
    [TestCase("<ext:thing><xsl:fallback>one</xsl:fallback><xsl:fallback>two</xsl:fallback></ext:thing>", "onetwo")]
    [TestCase("<ext:thing/>", "XTDE1450")]
    public void ExtensionInstruction_RunsItsFallbackOrIsXTDE1450(string instruction, string expected)
    {
        // Arrange
        string xsl =
            "<xsl:stylesheet version='2.0' xmlns:xsl='" + XsltNs + "' xmlns:ext='http://example.com/ext' extension-element-prefixes='ext'>" +
            "<xsl:template match='/'>" + instruction + "</xsl:template></xsl:stylesheet>";

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ElementInAnExtensionNamespaceNotListedAsExtension_IsAResultElement()
    {
        // Arrange: without extension-element-prefixes the element is literal result content.
        string xsl =
            "<xsl:stylesheet version='2.0' xmlns:xsl='" + XsltNs + "' xmlns:ext='http://example.com/ext'>" +
            "<xsl:template match='/'><ext:thing/></xsl:template></xsl:stylesheet>";

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Does.StartWith("<ext:thing"));
    }

    [Test]
    public void Variable_UsedOnlyInAnInnerExpression_IsStillSeeded()
    {
        // Arrange: $a is used in the for-each select, $b only inside the body, $c not at all.
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:variable name='a' select='(1, 2)'/><xsl:variable name='b' select='10'/><xsl:variable name='c' select='99'/>" +
            "<xsl:for-each select='$a'><xsl:value-of select='. + $b'/>,</xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("11,12,"));
    }

    [Test]
    public void Regex_ManyDistinctPatterns_StillMatchCorrectly()
    {
        // Arrange: more patterns than the cache keeps.
        string xsl = Wrap(
            "<xsl:template match='/'><xsl:value-of select=\"count(for $i in 1 to 2500 return (if (matches(string($i), concat('^', $i, '$'))) then 1 else ()))\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("2500"));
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
