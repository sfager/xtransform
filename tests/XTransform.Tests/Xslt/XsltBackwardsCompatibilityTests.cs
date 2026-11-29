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

/// <summary>
/// P4-25: backwards-compatible behaviour (XSLT 2.0 §3.8, XPath 2.0 §3.1.5, §3.4, §3.5.2) for stylesheets whose version is below 2.0.
/// </summary>
[TestFixture]
internal sealed class XsltBackwardsCompatibilityTests
{
    private const string XsltNs = "http://www.w3.org/1999/XSL/Transform";

    [TestCase("1.0", "1")]
    [TestCase("2.0", "1 2 3")]
    public void ValueOf_SequenceSelect_UsesFirstItemOnlyInCompatibilityMode(string version, string expected)
    {
        // Arrange
        string xsl = Wrap(version, "<xsl:template match='/'><xsl:value-of select='(1, 2, 3)'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ValueOf_WithSeparator_UsesEveryItemEvenInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select='(1, 2, 3)' separator=','/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("1,2,3"));
    }

    [TestCase("1.0", "NaN")]
    public void Arithmetic_EmptyOperand_GivesNaNInCompatibilityMode(string version, string expected)
    {
        // Arrange
        string xsl = Wrap(version, "<xsl:template match='/'><xsl:value-of select='() + 1'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Arithmetic_EmptyOperand_GivesEmptyInVersion2()
    {
        // Arrange
        string xsl = Wrap("2.0", "<xsl:template match='/'><xsl:value-of select='count(() + 1)'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("0"));
    }

    [Test]
    public void Arithmetic_StringAndBooleanOperands_ConvertWithNumber()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select=\"concat('1' + 2, ',', true() + 1, ',', 'x' + 1)\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("3,2,NaN"));
    }

    [Test]
    public void Arithmetic_SequenceOperand_UsesFirstItem()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select='(10, 20) + 1'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("11"));
    }

    [TestCase("1.0", "'1' = 1", "true")]
    [TestCase("1.0", "'a' = true()", "true")]
    [TestCase("1.0", "'' = true()", "false")]
    [TestCase("1.0", "'a' &lt; 'b'", "false")]
    [TestCase("1.0", "(1, 2) = true()", "FORG0006")]
    public void GeneralComparison_CompatibilityRules(string version, string expression, string expected)
    {
        // Arrange
        string xsl = Wrap(version, $"<xsl:template match='/'><xsl:value-of select=\"{expression}\"/></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void GeneralComparison_StringWithNumber_IsATypeErrorInVersion2()
    {
        // Arrange
        string xsl = Wrap("2.0", "<xsl:template match='/'><xsl:value-of select=\"'1' = 1\"/></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("XPTY0004"));
    }

    [Test]
    public void FunctionCall_SingleItemParameter_TakesFirstItemInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select='string-length(doc/a)'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><a>abc</a><a>de</a></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("3"));
    }

    [Test]
    public void FunctionCall_NumericParameter_ConvertsStringWithNumber()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select=\"round('2.7')\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("3"));
    }


    [Test]
    public void FormatNumber_NonNumericValue_IsNaNInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select=\"format-number('abc', '#.0')\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("NaN"));
    }
    [Test]
    public void Range_SequenceOperand_UsesFirstItemInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select='(1 to 5) to (3, 4)' separator=','/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("1,2,3"));
    }

    [Test]
    public void UnknownFunction_InCompatibilityMode_IsADynamicErrorOnlyWhenEvaluated()
    {
        // Arrange
        string unevaluated = Wrap("1.0", "<xsl:template match='/'><out><xsl:if test='false()'><xsl:value-of select='nosuch(1)'/></xsl:if></out></xsl:template>");
        string evaluated = Wrap("1.0", "<xsl:template match='/'><xsl:value-of select='nosuch(1)'/></xsl:template>");

        // Act
        string ok = Transform(unevaluated, "<doc/>");
        string failure = Run(evaluated, "<doc/>");

        // Assert
        Assert.That(ok, Is.EqualTo("<out />"));
        Assert.That(failure, Is.EqualTo("XPST0017"));
    }

    [Test]
    public void UnknownFunction_InVersion2_IsAStaticError()
    {
        // Arrange
        string xsl = Wrap("2.0", "<xsl:template match='/'><out><xsl:if test='false()'><xsl:value-of select='nosuch(1)'/></xsl:if></out></xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("XPST0017"));
    }

    [Test]
    public void ElementVersion_OverridesTheStylesheetVersion()
    {
        // Arrange
        string xsl = Wrap(
            "2.0",
            "<xsl:template match='/'><out xsl:version='1.0'><xsl:value-of select='(1, 2)'/></out></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("<out>1</out>"));
    }

    [Test]
    public void CallTemplate_UnwantedParameter_IsIgnoredInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap(
            "1.0",
            "<xsl:template match='/'><xsl:call-template name='t'><xsl:with-param name='unwanted' select='1'/></xsl:call-template></xsl:template>" +
            "<xsl:template name='t'>ok</xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("ok"));
    }

    [Test]
    public void CallTemplate_UnwantedParameter_IsAStaticErrorInVersion2()
    {
        // Arrange
        string xsl = Wrap(
            "2.0",
            "<xsl:template match='/'><xsl:call-template name='t'><xsl:with-param name='unwanted' select='1'/></xsl:call-template></xsl:template>" +
            "<xsl:template name='t'>ok</xsl:template>");

        // Act
        string result = Run(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("XTSE0680"));
    }

    [TestCase("()", "NaN")]
    [TestCase("'apples'", "NaN")]
    [TestCase("(3, 4)", "3")]
    public void Number_ValueThatIsNotANumber_GivesNaNInCompatibilityMode(string value, string expected)
    {
        // Arrange
        string xsl = Wrap("1.0", $"<xsl:template match='/'><xsl:number value=\"{value}\"/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Sort_KeyWithSeveralItems_UsesTheFirstInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap(
            "1.0",
            "<xsl:template match='/'><xsl:for-each select='doc/i'><xsl:sort select='(@k, @j)'/><xsl:value-of select='.'/></xsl:for-each></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc><i k='2' j='1'>a</i><i k='1' j='2'>b</i></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("ba"));
    }

    [Test]
    public void AttributeValueTemplate_SequenceValue_UsesFirstItemInCompatibilityMode()
    {
        // Arrange
        string xsl = Wrap("1.0", "<xsl:template match='/'><out a='{(1, 2, 3)}'/></xsl:template>");

        // Act
        string result = Transform(xsl, "<doc/>");

        // Assert
        Assert.That(result, Is.EqualTo("<out a=\"1\" />"));
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private static string Wrap(string version, string body) =>
        $"<xsl:stylesheet version='{version}' xmlns:xsl='{XsltNs}'>{body}</xsl:stylesheet>";

    // The result as text, or the error code when the transformation fails.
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
