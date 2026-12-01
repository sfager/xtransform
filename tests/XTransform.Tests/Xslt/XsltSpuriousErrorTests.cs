using System.IO;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P5-05: stylesheets that are valid XSLT 2.0 and used to be rejected, or that raised an error they should not.</summary>
[TestFixture]
internal sealed class XsltSpuriousErrorTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    private static string Sheet(string body, string attributes = "", string version = "2.0") =>
        "<xsl:stylesheet version=\"" + version + "\" xmlns:xsl=\"" + Xsl + "\" " + attributes + ">"
        + "<xsl:output omit-xml-declaration=\"yes\"/>" + body + "</xsl:stylesheet>";

    // The result text, or the error code that ended the compile or the run.
    private static string Run(string stylesheet, string input = "<doc/>")
    {
        try
        {
            XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));
            StringWriter output = new StringWriter();
            using XmlReader reader = XmlReader.Create(new StringReader(input));
            executable.CreateTransformer().Transform(reader, output);
            return output.ToString();
        }
        catch (XsltStaticException ex)
        {
            return ex.Errors[0].Code.LocalName;
        }
        catch (XTransformException ex)
        {
            return ex.ErrorCode.LocalName;
        }
    }

    // ── Attribute value templates ──

    [Test]
    public void Avt_ExpressionHoldsAnXPathCommentWithBraces_IsParsed()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><out test=\"some{('exp', (: a } brace and { another :) 23)}stuff\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("<out test=\"someexp 23stuff\" />"));
    }

    [Test]
    public void Avt_AttributeOfATopLevelDataElement_IsNotATemplate()
    {
        // Arrange: my:data is data (XSLT 2.0 §3.6.2), so its lone braces are plain text.
        string xslt = Sheet(
            "<xsl:template match=\"/\"><out/></xsl:template><my:data att=\"}\" xmlns:my=\"urn:my\"><my:sub att=\"{\"/></my:data>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("<out />"));
    }

    [Test]
    public void Avt_LoneRightBraceInALiteralResultElement_StillRaisesXTSE0370()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><out a=\"}\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTSE0370"));
    }

    // ── XPath ──

    [Test]
    public void Path_NameAfterMultiplicationStar_IsANameTest()
    {
        // Arrange: in `' 6 ' * div` the star multiplies and `div` is an element name.
        string xslt = Sheet("<xsl:template match=\"doc\"><xsl:value-of select=\"' 6 ' * div\"/></xsl:template>", version: "1.0");

        // Act
        string result = Run(xslt, "<doc><div>7</div></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("42"));
    }

    [Test]
    public void Predicate_YieldsSeveralNodes_IsTrue()
    {
        // Arrange: [attribute()] is a sequence of two nodes, whose effective boolean value is true.
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"count(//*[attribute()])\"/></xsl:template>");

        // Act
        string result = Run(xslt, "<r><a x=\"1\" y=\"2\"/><b/><c z=\"3\"/></r>");

        // Assert
        Assert.That(result, Is.EqualTo("2"));
    }

    [Test]
    public void Predicate_YieldsSeveralAtomicValues_RaisesFORG0006()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"count(//*[(1, 2)])\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt, "<r><a/></r>"), Is.EqualTo("FORG0006"));
    }

    [TestCase("resolve-uri('g:h', 'http://a/b/c/d;p?q')", "g:h")]
    [TestCase("resolve-uri('g', 'http://a/b/c/d;p?q')", "http://a/b/c/g")]
    [TestCase("resolve-uri('http://x/y', 'http://a/b')", "http://x/y")]
    public void ResolveUri_ReferenceWithAScheme_IsReturnedAsItIs(string call, string expected)
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"" + call + "\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo(expected));
    }

    [Test]
    public void ExslNodeSet_ReturnsItsArgumentAsNodes()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"f\"><a>1</a><a>2</a></xsl:variable>"
            + "<xsl:value-of select=\"count(exsl:node-set($f)/a)\"/></xsl:template>",
            "xmlns:exsl=\"http://exslt.org/common\" exclude-result-prefixes=\"exsl\"");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("2"));
    }

    // ── Instructions ──

    [TestCase("bad -- content", "<!--bad - - content-->")]
    [TestCase("oops-", "<!--oops- -->")]
    [TestCase("a---b", "<!--a- - -b-->")]
    [TestCase("fine - text", "<!--fine - text-->")]
    public void Comment_ContentWithHyphens_GetsSpacesInsteadOfAnError(string content, string expected)
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:comment>" + content + "</xsl:comment></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo(expected));
    }

    // ── White space under xml:space="preserve" ──

    [Test]
    public void Whitespace_PreservedInAnalyzeString_IsNotContent()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:analyze-string select=\"'abracadabra'\" regex=\"bra\" xml:space=\"preserve\">\n   "
            + "<xsl:matching-substring>*</xsl:matching-substring>\n   <xsl:non-matching-substring><xsl:value-of select=\".\"/></xsl:non-matching-substring>\n"
            + "</xsl:analyze-string></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("a*cada*"));
    }

    [Test]
    public void Whitespace_PreservedInAttributeSet_IsNotContent()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:attribute-set name=\"s\" xml:space=\"preserve\">\n  <xsl:attribute name=\"color\">red</xsl:attribute>\n  </xsl:attribute-set>"
            + "<xsl:template match=\"/\"><item xsl:use-attribute-sets=\"s\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("<item color=\"red\" />"));
    }

    [Test]
    public void Whitespace_PreservedBeforeATemplateParameter_IsNotContent()
    {
        // Arrange: the white space before the xsl:param is dropped, the white space between the output elements is kept.
        string xslt = Sheet(
            "<xsl:template match=\"/\" xml:space=\"preserve\">\n  <xsl:param name=\"p\" select=\"'v'\"/>\n<a/> <b/></xsl:template>");

        // Act
        string result = Run(xslt);

        // Assert
        Assert.That(result, Is.EqualTo("\n<a /> <b />"));
    }
}
