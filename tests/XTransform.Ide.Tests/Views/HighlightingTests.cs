using System.Linq;
using System.Threading;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using NUnit.Framework;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class HighlightingTests
{
    // The colour name the highlighter gives the character at 0-based column `column` of the first line of `text`.
    private static string? ColourAt(string text, int column)
    {
        TextDocument document = new TextDocument(text);
        DocumentHighlighter highlighter = new DocumentHighlighter(document, Highlighting.Xslt);
        HighlightedLine line = highlighter.HighlightLine(1);
        HighlightedSection? section = line.Sections.LastOrDefault(s => s.Offset <= column && column < s.Offset + s.Length);
        return section?.Color.Name;
    }

    [Test]
    public void Xslt_Definition_LoadsFromTheEmbeddedResource()
    {
        // Arrange / Act
        IHighlightingDefinition definition = Highlighting.Xslt;

        // Assert
        Assert.That(definition.Name, Is.EqualTo("XSLT"));
    }

    [Test]
    public void Xslt_XslElementName_GetsTheXslColour()
    {
        // Arrange / Act / Assert
        Assert.That(ColourAt("<xsl:template match=\"/a\">", 3), Is.EqualTo("XslTag"));
        Assert.That(ColourAt("</xsl:template>", 5), Is.EqualTo("XslTag"));
    }

    [Test]
    public void Xslt_XPathAttributeValue_GetsTheXPathColour()
    {
        // Arrange / Act / Assert: the 'a' in match="/a"
        Assert.That(ColourAt("<xsl:template match=\"/a\">", 21), Is.EqualTo("XPath"));
        Assert.That(ColourAt("<xsl:value-of select='count(//i)'/>", 24), Is.EqualTo("XPath"));
    }

    [Test]
    public void Xslt_OtherXslAttributeValue_IsAnOrdinaryAttributeValue()
    {
        // Arrange / Act / Assert: name="t" is not an XPath
        Assert.That(ColourAt("<xsl:template name=\"t\">", 20), Is.EqualTo("AttributeValue"));
    }

    [Test]
    public void Xslt_LiteralResultElement_IsColouredAsPlainXml()
    {
        // Arrange / Act / Assert
        Assert.That(ColourAt("<item id=\"1\">", 2), Is.EqualTo("XmlTag"));
        Assert.That(ColourAt("<item id=\"1\">", 6), Is.EqualTo("AttributeName"));
        Assert.That(ColourAt("<item id=\"1\">", 10), Is.EqualTo("AttributeValue"));
    }

    [Test]
    public void Xslt_Comment_IsColouredAsAComment()
    {
        // Arrange / Act / Assert
        Assert.That(ColourAt("<!-- xsl:template -->", 8), Is.EqualTo("Comment"));
    }

    [Test]
    public void For_Kind_XsltGetsTheXsltDefinitionAndXmlGetsTheBuiltInOne()
    {
        // Arrange / Act / Assert
        Assert.That(Highlighting.For(DocumentKind.Xslt)!.Name, Is.EqualTo("XSLT"));
        Assert.That(Highlighting.For(DocumentKind.Xml)!.Name, Is.EqualTo("XML"));
    }

    [TestCase("xml", "XML")]
    [TestCase("xhtml", "XML")]
    [TestCase("html", "HTML")]
    [TestCase("text", null)]
    public void OutputViewModel_Method_ChoosesTheHighlighting(string method, string? expected)
    {
        // Arrange / Act
        OutputViewModel output = new OutputViewModel("Result", "x", method);

        // Assert
        Assert.That(output.HighlightingName, Is.EqualTo(expected));
    }

    [TestCase("xml", ".xml")]
    [TestCase("html", ".html")]
    [TestCase("xhtml", ".html")]
    [TestCase("text", ".txt")]
    public void OutputViewModel_Method_ChoosesTheFileExtension(string method, string expected)
    {
        // Arrange / Act / Assert
        Assert.That(new OutputViewModel("Result", "x", method).Extension, Is.EqualTo(expected));
    }
}
