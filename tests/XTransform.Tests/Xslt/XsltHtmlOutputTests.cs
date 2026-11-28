using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P4-17: the html and xhtml output methods (Serialization 2.0 §6 and §7).</summary>
[TestFixture]
internal sealed class XsltHtmlOutputTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";
    private const string Xhtml = "http://www.w3.org/1999/xhtml";

    // ── html: elements ──────────────────────────────────────────────────────

    [TestCase("<br/>", "<br>")]
    [TestCase("<hr/>", "<hr>")]
    [TestCase("<img src='a.png'/>", "<img src=\"a.png\">")]
    [TestCase("<input type='text'/>", "<input type=\"text\">")]
    [TestCase("<BR/>", "<BR>")]
    [TestCase("<p/>", "<p></p>")]
    [TestCase("<div/>", "<div></div>")]
    [TestCase("<p>a</p>", "<p>a</p>")]
    public void Html_Elements_EmptyElementsHaveNoEndTag(string literal, string expected)
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, literal);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("<option selected='selected'/>", "<option selected></option>")]
    [TestCase("<input checked='CHECKED'/>", "<input checked>")]
    [TestCase("<option selected='yes'/>", "<option selected=\"yes\"></option>")]
    [TestCase("<a name='selected'/>", "<a name=\"selected\"></a>")]
    public void Html_BooleanAttributes_AreMinimizedWhenTheValueIsTheName(string literal, string expected)
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, literal);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Html_ScriptAndStyle_AreNotEscaped()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<script>if (a &lt; b &amp;&amp; c) {}</script><style>a &gt; b {}</style><p>a &lt; b &amp; c</p>");

        // Assert
        Assert.That(result, Is.EqualTo("<script>if (a < b && c) {}</script><style>a > b {}</style><p>a &lt; b &amp; c</p>"));
    }

    [Test]
    public void Html_AttributeValues_EscapeTheAmpersandAndTheQuotationMark()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<a title='a &amp; b &quot;c&quot; &lt;d&gt;'>x</a>");

        // Assert
        Assert.That(result, Is.EqualTo("<a title=\"a &amp; b &quot;c&quot; <d>\">x</a>"));
    }

    [Test]
    public void Html_NamespaceDeclarations_AreNotWritten()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<p xmlns:x='urn:x' x:a='1'>t</p>");

        // Assert
        Assert.That(result, Is.EqualTo("<p x:a=\"1\">t</p>"));
    }

    [Test]
    public void Html_ProcessingInstructionAndComment_EndWithGreaterThan()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<p><xsl:processing-instruction name='php'>echo 1;</xsl:processing-instruction><xsl:comment>c</xsl:comment></p>");

        // Assert
        Assert.That(result, Is.EqualTo("<p><?php echo 1;><!--c--></p>"));
    }

    [Test]
    public void Html_NoXmlDeclaration_IsWrittenEvenWhenNotOmitted()
    {
        // Arrange
        string output = "method='html' omit-xml-declaration='no'";

        // Act
        string result = Run(output, "<p/>");

        // Assert
        Assert.That(result, Does.Not.Contain("<?xml"));
    }

    // ── html: doctype ───────────────────────────────────────────────────────

    [TestCase("method='html' doctype-public='-//W3C//DTD HTML 4.01//EN' doctype-system='http://www.w3.org/TR/html4/strict.dtd'",
        "<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><html></html>")]
    [TestCase("method='html' doctype-public='-//W3C//DTD HTML 4.01//EN'", "<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.01//EN\"><html></html>")]
    [TestCase("method='html' doctype-system='about:legacy-compat'", "<!DOCTYPE HTML SYSTEM \"about:legacy-compat\"><html></html>")]
    [TestCase("method='html' version='5.0'", "<!DOCTYPE html><html></html>")]
    [TestCase("method='html' version='5'", "<!DOCTYPE html><html></html>")]
    [TestCase("method='html'", "<html></html>")]
    public void Html_Doctype_FollowsTheDeclaration(string output, string expected)
    {
        // Arrange
        string literal = "<html/>";

        // Act
        string result = Run(output, literal);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Html5_VoidElements_IncludeTheHtml5Additions()
    {
        // Arrange
        string output = "method='html' version='5.0'";

        // Act
        string result = Run(output, "<body><wbr/><source src='a'/></body>");

        // Assert
        Assert.That(result, Is.EqualTo("<body><wbr><source src=\"a\"></body>"));
    }

    // ── html: content type and URI attributes ───────────────────────────────

    [Test]
    public void Html_Head_GetsAContentTypeMetaAsItsFirstChild()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<html><head><title>t</title></head></html>");

        // Assert
        Assert.That(result, Is.EqualTo("<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><title>t</title></head></html>"));
    }

    [Test]
    public void Html_IncludeContentTypeNo_AddsNoMeta()
    {
        // Arrange
        string output = "method='html' include-content-type='no'";

        // Act
        string result = Run(output, "<html><head><title>t</title></head></html>");

        // Assert
        Assert.That(result, Is.EqualTo("<html><head><title>t</title></head></html>"));
    }

    [Test]
    public void Html_MediaType_NamesTheTypeInTheMeta()
    {
        // Arrange
        string output = "method='html' media-type='application/xhtml+xml' encoding='iso-8859-1'";

        // Act
        string result = Run(output, "<HEAD/>");

        // Assert
        Assert.That(result, Is.EqualTo("<HEAD><meta http-equiv=\"Content-Type\" content=\"application/xhtml+xml; charset=ISO-8859-1\"></HEAD>"));
    }

    [Test]
    public void Html_ExistingContentTypeMeta_IsReplaced()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<html><head><META http-equiv='content-type' content='text/plain'/><title>t</title></head></html>");

        // Assert
        Assert.That(result, Is.EqualTo("<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><title>t</title></head></html>"));
    }

    [Test]
    public void Html_OtherMeta_IsKept()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<head><meta name='author' content='me'/></head>");

        // Assert
        Assert.That(result, Is.EqualTo("<head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><meta name=\"author\" content=\"me\"></head>"));
    }

    [TestCase("method='html'", "<a href=\"http://x.org/a b?q=%C3%A9\">l</a>")]
    [TestCase("method='html' escape-uri-attributes='no'", "<a href=\"http://x.org/a b?q=é\">l</a>")]
    public void Html_EscapeUriAttributes_EscapesNonAsciiCharacters(string output, string expected)
    {
        // Arrange
        string literal = "<a href='http://x.org/a b?q=é'>l</a>";

        // Act
        string result = Run(output, literal);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Html_EscapeUriAttributes_LeavesOtherAttributesAlone()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<a title='é'>l</a>");

        // Assert
        Assert.That(result, Is.EqualTo("<a title=\"é\">l</a>"));
    }

    [Test]
    public void Html_UriAttribute_IsNormalizedToFormCBeforeEscaping()
    {
        // Arrange
        string output = "method='html'";

        // Act
        string result = Run(output, "<a href='å'>l</a>");

        // Assert
        Assert.That(result, Is.EqualTo("<a href=\"%C3%A5\">l</a>"));
    }

    // ── html: indentation ───────────────────────────────────────────────────

    [Test]
    public void Html_Indent_AddsWhitespaceAroundBlockElementsOnly()
    {
        // Arrange
        string output = "method='html' indent='yes' include-content-type='no'";

        // Act
        string result = Run(output, "<html><body><p>a <b>b</b></p><div><p>c</p><p>d</p></div></body></html>");

        // Assert
        Assert.That(
            result,
            Is.EqualTo("<html>\n  <body>\n    <p>a <b>b</b></p>\n    <div>\n      <p>c</p>\n      <p>d</p>\n    </div>\n  </body>\n</html>"));
    }

    [Test]
    public void Html_Indent_DoesNotTouchPreformattedContent()
    {
        // Arrange
        string output = "method='html' indent='yes'";

        // Act
        string result = Run(output, "<div><pre><b>x</b><i>y</i></pre></div>");

        // Assert
        Assert.That(result, Is.EqualTo("<div>\n  <pre><b>x</b><i>y</i></pre>\n</div>"));
    }

    // ── html: default method and errors ─────────────────────────────────────

    [TestCase("<html><body><br/></body></html>", "<html><body><br></body></html>")]
    [TestCase("<HTML><br/></HTML>", "<HTML><br></HTML>")]
    [TestCase("<doc><br/></doc>", "<doc><br /></doc>")]
    public void NoMethod_RootElementHtml_SelectsTheHtmlMethod(string literal, string expected)
    {
        // Arrange
        string output = "omit-xml-declaration='yes'";

        // Act
        string result = Run(output, literal);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("2.0", "<html xmlns=\"http://www.w3.org/1999/xhtml\"><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\" /></head><p></p></html>")]
    [TestCase("1.0", "<html xmlns=\"http://www.w3.org/1999/xhtml\"><head /><p /></html>")]
    public void NoMethod_RootElementHtmlInTheXhtmlNamespace_SelectsXhtmlUnlessTheStylesheetIsVersion10(string version, string expected)
    {
        // Arrange
        string literal = "<html xmlns='" + Xhtml + "'><head/><p/></html>";

        // Act
        string result = Run("omit-xml-declaration='yes'", literal, stylesheetVersion: version);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Html_ControlCharacterInText_RaisesSere0014()
    {
        // Arrange
        string output = "method='html'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<doc>&#x9f;</doc>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SERE0014));
    }

    [Test]
    public void Html_GreaterThanInProcessingInstruction_RaisesSere0015()
    {
        // Arrange
        string output = "method='html'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(
            () => Run(output, "<doc><xsl:processing-instruction name='p'>a&gt;b</xsl:processing-instruction></doc>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SERE0015));
    }

    [Test]
    public void Html_UnsupportedVersion_RaisesSesu0013()
    {
        // Arrange
        string output = "method='html' version='0.0'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<doc/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SESU0013));
    }

    [TestCase("html")]
    [TestCase("xhtml")]
    public void UnsupportedNormalizationForm_RaisesSesu0011(string method)
    {
        // Arrange
        string output = "method='" + method + "' normalization-form='ABC'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<doc/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SESU0011));
    }

    [Test]
    public void Html_NormalizationFormNfc_ComposesTheText()
    {
        // Arrange
        string output = "method='html' normalization-form='NFC'";

        // Act
        string result = Run(output, "<p>å</p>");

        // Assert
        Assert.That(result, Is.EqualTo("<p>å</p>"));
    }

    // ── xhtml ───────────────────────────────────────────────────────────────

    [TestCase("<br/>", "<br />")]
    [TestCase("<img src='a'/>", "<img src=\"a\" />")]
    [TestCase("<p/>", "<p></p>")]
    [TestCase("<div/>", "<div></div>")]
    [TestCase("<p>t</p>", "<p>t</p>")]
    public void Xhtml_ElementsInTheXhtmlNamespace_FollowTheEmptyElementList(string literal, string expected)
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";
        string wrapped = "<div xmlns='" + Xhtml + "'>" + literal + "</div>";

        // Act
        string result = Run(output, wrapped);

        // Assert
        Assert.That(result, Is.EqualTo("<div xmlns=\"" + Xhtml + "\">" + expected + "</div>"));
    }

    [Test]
    public void Xhtml_ElementsOutsideTheXhtmlNamespace_AreWrittenAsXml()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<doc><p/><br/></doc>");

        // Assert
        Assert.That(result, Is.EqualTo("<doc><p /><br /></doc>"));
    }

    [Test]
    public void Xhtml_Default_WritesTheXmlDeclaration()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='no'";

        // Act
        string result = Run(output, "<doc/>");

        // Assert
        Assert.That(result, Does.StartWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>"));
    }

    [Test]
    public void Xhtml_BooleanAttributes_AreNotMinimized()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<option xmlns='" + Xhtml + "' selected='selected'/>");

        // Assert
        Assert.That(result, Is.EqualTo("<option xmlns=\"" + Xhtml + "\" selected=\"selected\"></option>"));
    }

    [Test]
    public void Xhtml_Head_GetsAContentTypeMeta()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<html xmlns='" + Xhtml + "'><head><title>t</title></head></html>");

        // Assert
        Assert.That(
            result,
            Is.EqualTo("<html xmlns=\"" + Xhtml + "\"><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\" /><title>t</title></head></html>"));
    }

    [Test]
    public void Xhtml_Head_OutsideTheXhtmlNamespace_GetsNoMeta()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<html><head/></html>");

        // Assert
        Assert.That(result, Is.EqualTo("<html><head /></html>"));
    }

    [Test]
    public void Xhtml_DoctypePublicAlone_IsIgnoredAndSystemIsWritten()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes' doctype-public='-//W3C//DTD XHTML 1.0 Strict//EN'";
        string withSystem = output + " doctype-system='http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd'";

        // Act
        string alone = Run(output, "<html/>");
        string both = Run(withSystem, "<html/>");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(alone, Is.EqualTo("<html />"));
            Assert.That(
                both,
                Is.EqualTo("<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html />"));
        });
    }

    [Test]
    public void Xhtml_Html5_WritesTheShortDoctype()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes' html-version='5.0'";

        // Act
        string result = Run(output, "<html/>", stylesheetVersion: "3.0");

        // Assert
        Assert.That(result, Is.EqualTo("<!DOCTYPE html><html />"));
    }

    [Test]
    public void Xhtml_AttributeValues_WriteTheQuotationMarkAsACharacterReference()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<a title='x&quot;y&amp;z&lt;'/>");

        // Assert
        Assert.That(result, Is.EqualTo("<a title=\"x&#34;y&amp;z&lt;\" />"));
    }

    [Test]
    public void Xhtml_ControlCharacters_AreWrittenAsReferences()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<a href='&#x96;'>&#x85;</a>");

        // Assert
        Assert.That(result, Is.EqualTo("<a href=\"&#150;\">&#x85;</a>"));
    }

    [Test]
    public void Xhtml_UriAttributes_AreEscapedInTheXhtmlNamespaceOnly()
    {
        // Arrange
        string output = "method='xhtml' omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<a xmlns='" + Xhtml + "' href='¡' accesskey='¡'/>");

        // Assert
        Assert.That(result, Is.EqualTo("<a xmlns=\"" + Xhtml + "\" href=\"%C2%A1\" accesskey=\"¡\"></a>"));
    }

    // ── xml: cdata sections and the output encoding ─────────────────────────

    [Test]
    public void Xml_CdataSection_EndsAroundACharacterTheEncodingCannotRepresent()
    {
        // Arrange
        string output = "method='xml' omit-xml-declaration='yes' encoding='us-ascii' cdata-section-elements='c'";

        // Act
        string result = Run(output, "<c>a©b</c>");

        // Assert
        Assert.That(result, Is.EqualTo("<c><![CDATA[a]]>&#169;<![CDATA[b]]></c>"));
    }

    [Test]
    public void Xml_CdataSectionElements_UnprefixedNamesUseTheDefaultNamespace()
    {
        // Arrange
        string output = "method='xml' omit-xml-declaration='yes' cdata-section-elements='c'";

        // Act
        string result = Run(output, "<doc xmlns='urn:d'><c>a&amp;b</c></doc>", defaultNamespace: "urn:d");

        // Assert
        Assert.That(result, Is.EqualTo("<doc xmlns=\"urn:d\"><c><![CDATA[a&b]]></c></doc>"));
    }

    // ── xsl:result-document ─────────────────────────────────────────────────

    [Test]
    public void ResultDocument_MethodHtml_WritesHtmlToTheSecondaryResult()
    {
        // Arrange
        string xsl = "<xsl:stylesheet version='2.0' xmlns:xsl='" + Xsl + "'><xsl:output omit-xml-declaration='yes'/>"
            + "<xsl:template match='/'><xsl:result-document href='out.html' method='html' include-content-type='no'><p>a<br/></p></xsl:result-document><done/></xsl:template>"
            + "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(xsl)).CreateTransformer();
        CollectingHandler handler = new CollectingHandler();
        transformer.ResultDocumentHandler = handler;
        transformer.BaseOutputUri = new System.Uri("file:///tmp/");

        // Act
        string principal = Transform(transformer, "<d/>");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(principal, Is.EqualTo("<done />"));
            Assert.That(handler.Output, Is.EqualTo("<p>a<br></p>"));
        });
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static string Run(string outputAttributes, string literal, string? defaultNamespace = null, string stylesheetVersion = "2.0")
    {
        string output = outputAttributes.Length == 0 ? string.Empty : "<xsl:output " + outputAttributes + "/>";
        string xsl = "<xsl:stylesheet version='" + stylesheetVersion + "' xmlns:xsl='" + Xsl + "'"
            + (defaultNamespace is null ? string.Empty : " xmlns='" + defaultNamespace + "'")
            + ">" + output + "<xsl:template match='/'>" + literal + "</xsl:template></xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(xsl)).CreateTransformer();
        return Transform(transformer, "<d/>");
    }

    private static string Transform(XsltTransformer transformer, string input)
    {
        using MemoryStream inputStream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        using MemoryStream output = new MemoryStream();
        transformer.Transform(inputStream, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private sealed class CollectingHandler : IResultDocumentHandler
    {
        public string Output { get; private set; } = string.Empty;

        public Stream Open(System.Uri uri) => new MemoryStream();

        public void Close(System.Uri uri, Stream stream) => Output = Encoding.UTF8.GetString(((MemoryStream)stream).ToArray());
    }
}