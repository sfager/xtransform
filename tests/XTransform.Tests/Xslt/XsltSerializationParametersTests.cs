using System.IO;
using System.Text;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P4-18: character maps, disable-output-escaping, normalization-form and the serialization error codes.</summary>
[TestFixture]
internal sealed class XsltSerializationParametersTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    // ── Character maps ──────────────────────────────────────────────────────

    [Test]
    public void CharacterMap_ReplacesCharactersInTextAndAttributeValues()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='a' string='[A]'/></xsl:character-map>";

        // Act
        string result = Run("omit-xml-declaration='yes' use-character-maps='m'", "<p x='banana'>banana</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<p x=\"b[A]n[A]n[A]\">b[A]n[A]n[A]</p>"));
    }

    [Test]
    public void CharacterMap_ReplacementIsWrittenWithoutEscaping()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='x' string='&lt;b&gt; &amp;amp; &quot;'/></xsl:character-map>";

        // Act
        string result = Run("omit-xml-declaration='yes' use-character-maps='m'", "<p t='x'>x &amp; y</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<p t=\"<b> &amp; \"\"><b> &amp; \" &amp; y</p>"));
    }

    [Test]
    public void CharacterMap_ReplacementOfASupplementaryCharacter_IsFound()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='&#x10400;' string='D'/></xsl:character-map>";

        // Act
        string result = Run("omit-xml-declaration='yes' use-character-maps='m'", "<p>a&#x10400;b</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<p>aDb</p>"));
    }

    [Test]
    public void CharacterMap_UsedMapsAreIncluded_AndTheMapItselfWins()
    {
        // Arrange
        string maps =
            "<xsl:character-map name='outer' use-character-maps='inner'><xsl:output-character character='a' string='1'/></xsl:character-map>" +
            "<xsl:character-map name='inner'><xsl:output-character character='a' string='X'/><xsl:output-character character='b' string='2'/></xsl:character-map>";

        // Act
        string result = Run("omit-xml-declaration='yes' use-character-maps='outer'", "<p>abc</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<p>12c</p>"));
    }

    [Test]
    public void CharacterMap_LaterMapInTheListWins()
    {
        // Arrange
        string maps =
            "<xsl:character-map name='m1'><xsl:output-character character='a' string='1'/></xsl:character-map>" +
            "<xsl:character-map name='m2'><xsl:output-character character='a' string='2'/></xsl:character-map>";

        // Act
        string result = Run("omit-xml-declaration='yes' use-character-maps='m1 m2'", "<p>a</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<p>2</p>"));
    }

    [Test]
    public void CharacterMap_IsNotAppliedToCommentsNamesOrCdataSectionElements()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='a' string='[A]'/></xsl:character-map>";

        // Act
        string result = Run(
            "omit-xml-declaration='yes' use-character-maps='m' cdata-section-elements='c'",
            "<a><xsl:comment>a</xsl:comment><c>a</c><b>a</b></a>",
            maps);

        // Assert
        Assert.That(result, Is.EqualTo("<a><!--a--><c><![CDATA[a]]></c><b>[A]</b></a>"));
    }

    [Test]
    public void CharacterMap_AppliesToTheTextMethod()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='a' string='AA'/></xsl:character-map>";

        // Act
        string result = Run("method='text' use-character-maps='m'", "<p>banana</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("bAAnAAnAA"));
    }

    [Test]
    public void CharacterMap_InHtml_LeavesEscapedUriAttributesAlone()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='z' string='[Z]'/></xsl:character-map>";

        // Act
        string result = Run("method='html' use-character-maps='m' include-content-type='no'", "<a href='z.html'>z</a>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<a href=\"z.html\">[Z]</a>"));
    }

    [Test]
    public void CharacterMap_NamedInResultDocument_IsAddedToTheDefinitionsMap()
    {
        // Arrange
        string xsl = "<xsl:stylesheet version='2.0' xmlns:xsl='" + Xsl + "'><xsl:output omit-xml-declaration='yes'/>"
            + "<xsl:character-map name='m'><xsl:output-character character='a' string='[A]'/></xsl:character-map>"
            + "<xsl:template match='/'><xsl:result-document href='out.xml' omit-xml-declaration='yes' use-character-maps='m'><p>aba</p></xsl:result-document><p>aba</p></xsl:template>"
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
            Assert.That(principal, Is.EqualTo("<p>aba</p>"));
            Assert.That(handler.Output, Is.EqualTo("<p>[A]b[A]</p>"));
        });
    }

    [Test]
    public void CharacterMap_AppliesBeforeNormalization_AndTheReplacementIsNotNormalized()
    {
        // Arrange
        string maps = "<xsl:character-map name='m'><xsl:output-character character='c' string='#ç#'/></xsl:character-map>";

        // Act
        string result = Run("omit-xml-declaration='yes' use-character-maps='m' normalization-form='NFD'", "<p>cç</p>", maps);

        // Assert
        Assert.That(result, Is.EqualTo("<p>#ç#ç</p>"));
    }

    // ── disable-output-escaping ─────────────────────────────────────────────

    [Test]
    public void DisableOutputEscaping_XslText_IsWrittenAsItIs()
    {
        // Arrange
        string literal = "<p><xsl:text disable-output-escaping='yes'>&lt;b&gt;&amp;nbsp;</xsl:text></p>";

        // Act
        string result = Run("omit-xml-declaration='yes'", literal);

        // Assert
        Assert.That(result, Is.EqualTo("<p><b>&nbsp;</p>"));
    }

    [Test]
    public void DisableOutputEscaping_XslValueOf_IsWrittenAsItIs()
    {
        // Arrange
        string literal = "<p><xsl:value-of select=\"'&lt;i&gt;'\" disable-output-escaping='yes'/></p>";

        // Act
        string result = Run("omit-xml-declaration='yes'", literal);

        // Assert
        Assert.That(result, Is.EqualTo("<p><i></p>"));
    }

    [Test]
    public void DisableOutputEscaping_InATemporaryTree_HasNoEffect()
    {
        // Arrange
        string literal = "<xsl:variable name='v'><xsl:text disable-output-escaping='yes'>&lt;b&gt;</xsl:text></xsl:variable><p><xsl:copy-of select='$v'/></p>";

        // Act
        string result = Run("omit-xml-declaration='yes'", literal);

        // Assert
        Assert.That(result, Is.EqualTo("<p>&lt;b&gt;</p>"));
    }

    [Test]
    public void DisableOutputEscaping_WithTheTextMethod_IsHarmless()
    {
        // Arrange
        string literal = "<xsl:text disable-output-escaping='yes'>a&lt;b</xsl:text>";

        // Act
        string result = Run("method='text'", literal);

        // Assert
        Assert.That(result, Is.EqualTo("a<b"));
    }

    [Test]
    public void DisableOutputEscaping_WhenTheResultIsNotSerialized_IsIgnored()
    {
        // Arrange
        string xsl = "<xsl:stylesheet version='2.0' xmlns:xsl='" + Xsl + "'><xsl:template match='/'><p><xsl:text disable-output-escaping='yes'>&lt;b&gt;</xsl:text></p></xsl:template></xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(xsl)).CreateTransformer();
        using StringReader input = new StringReader("<d/>");
        using XmlReader reader = XmlReader.Create(input);

        // Act
        XdmSequence result = transformer.TransformToSequence(reader);

        // Assert
        Assert.That(result.GetIterator().Next()!.GetStringValue(), Is.EqualTo("<b>"));
    }

    // ── normalization-form ──────────────────────────────────────────────────

    [TestCase("NFC", "<p>å</p>")]
    [TestCase("NFD", "<p>å</p>")]
    [TestCase("none", "<p>å</p>")]
    public void NormalizationForm_Xml_NormalizesTheText(string form, string expected)
    {
        // Arrange
        string output = "omit-xml-declaration='yes' normalization-form='" + form + "'";

        // Act
        string result = Run(output, "<p>å</p>");

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void NormalizationForm_Text_NormalizesTheText()
    {
        // Arrange
        string output = "method='text' normalization-form='NFC'";

        // Act
        string result = Run(output, "<xsl:text>å</xsl:text>");

        // Assert
        Assert.That(result, Is.EqualTo("å"));
    }

    [Test]
    public void NormalizationForm_Unsupported_RaisesSesu0011ForTheXmlMethod()
    {
        // Arrange
        string output = "omit-xml-declaration='yes' normalization-form='fully-normalized'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<p/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SESU0011));
    }

    // ── Serialization errors of the xml method ──────────────────────────────

    [TestCase("standalone='yes'")]
    [TestCase("doctype-system='out.dtd'")]
    public void TwoElementsAtTheTop_WithStandaloneOrDoctypeSystem_RaiseSepm0004(string parameter)
    {
        // Arrange
        string output = parameter;

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<a/><b/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SEPM0004));
    }

    [Test]
    public void TextAtTheTop_WithDoctypeSystem_RaisesSepm0004()
    {
        // Arrange
        string output = "doctype-system='out.dtd'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<xsl:text>t</xsl:text><a/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SEPM0004));
    }

    [Test]
    public void TwoElementsAtTheTop_WithoutStandaloneOrDoctype_AreAllowed()
    {
        // Arrange
        string output = "omit-xml-declaration='yes'";

        // Act
        string result = Run(output, "<a/><b/>");

        // Assert
        Assert.That(result, Is.EqualTo("<a /><b />"));
    }

    [TestCase("omit-xml-declaration='yes' standalone='yes'")]
    [TestCase("omit-xml-declaration='yes' version='1.1' doctype-system='out.dtd'")]
    public void OmittedDeclaration_WithStandaloneOrAnotherVersionWithDoctype_RaisesSepm0009(string output)
    {
        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<a/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SEPM0009));
    }

    [Test]
    public void UndeclarePrefixes_WithXml10_RaisesSepm0010()
    {
        // Arrange
        string output = "undeclare-prefixes='yes' version='1.0'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<a/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SEPM0010));
    }

    [TestCase("method='xml'")]
    [TestCase("method='html'")]
    public void DoctypePublic_WithACharacterThatIsNotAPublicIdentifierCharacter_RaisesSepm0016(string method)
    {
        // Arrange
        string output = method + " doctype-public='[~]' doctype-system='x'";

        // Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(output, "<a/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.SEPM0016));
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static string Run(string outputAttributes, string literal, string declarations = "")
    {
        string xsl = "<xsl:stylesheet version='2.0' xmlns:xsl='" + Xsl + "'><xsl:output " + outputAttributes + "/>"
            + declarations + "<xsl:template match='/'>" + literal + "</xsl:template></xsl:stylesheet>";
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

        public System.IO.Stream Open(System.Uri uri) => new MemoryStream();

        public void Close(System.Uri uri, System.IO.Stream stream) => Output = Encoding.UTF8.GetString(((MemoryStream)stream).ToArray());
    }
}
