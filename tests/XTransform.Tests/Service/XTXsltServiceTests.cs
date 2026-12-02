#if NET8_0_OR_GREATER
using System;
using System.Xml;
using NUnit.Framework;
using XTransform.Service;

namespace XTransform.Tests.Service;

[TestFixture]
internal sealed class XTXsltServiceTests
{
    [Test]
    public void Transform_Xslt20Input_AppliesStylesheet()
    {
        // Arrange
        const string xml = "<document><name>Ada</name><name>Grace</name></document>";
        const string xslt =
            """
            <xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:output method="xml" omit-xml-declaration="yes"/>
              <xsl:template match="/">
                <names><xsl:value-of select="document/name" separator=", "/></names>
              </xsl:template>
            </xsl:stylesheet>
            """;
        XTXsltService service = new XTXsltService();

        // Act
        string result = service.Transform(xml, xslt);

        // Assert
        Assert.That(result, Is.EqualTo("<names>Ada, Grace</names>"));
    }

    [Test]
    public void Transform_InvalidXml_ThrowsXmlException()
    {
        // Arrange
        XTXsltService service = new XTXsltService();
        const string xslt =
            """
            <xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:template match="/"><result/></xsl:template>
            </xsl:stylesheet>
            """;

        // Act / Assert
        Assert.Throws<XmlException>(() => service.Transform("<document>", xslt));
    }

    [TestCase(null, "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'/>", "xml")]
    [TestCase("<document/>", null, "xslt")]
    public void Transform_NullArgument_ThrowsArgumentNullException(string? xml, string? xslt, string parameterName)
    {
        // Arrange
        XTXsltService service = new XTXsltService();

        // Act
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => service.Transform(xml!, xslt!))!;

        // Assert
        Assert.That(exception.ParamName, Is.EqualTo(parameterName));
    }

    [Test]
    public void Transform_XmlContainingDtd_ThrowsXmlException()
    {
        // Arrange
        XTXsltService service = new XTXsltService();
        const string xml = "<!DOCTYPE document [<!ELEMENT document ANY>]><document/>";
        const string xslt =
            """
            <xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:output method="xml" omit-xml-declaration="yes"/>
              <xsl:template match="/"><xsl:copy-of select="document"/></xsl:template>
            </xsl:stylesheet>
            """;

        // Act / Assert
        Assert.Throws<XmlException>(() => service.Transform(xml, xslt));
    }
}
#endif
