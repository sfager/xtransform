#if NET8_0_OR_GREATER
using System;
using System.Xml;
using NUnit.Framework;
using XTransform.Service;

namespace XTransform.Tests.Service;

[TestFixture]
internal sealed class MSXsltServiceTests
{
    [Test]
    public void Transform_ValidInput_AppliesStylesheet()
    {
        // Arrange
        const string xml = "<document><name>Ada</name></document>";
        const string xslt =
            """
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:output method="xml" omit-xml-declaration="yes"/>
              <xsl:template match="/">
                <greeting>Hello, <xsl:value-of select="document/name"/>!</greeting>
              </xsl:template>
            </xsl:stylesheet>
            """;
        MSXsltService service = new MSXsltService();

        // Act
        string result = service.Transform(xml, xslt);

        // Assert
        Assert.That(result, Is.EqualTo("<greeting>Hello, Ada!</greeting>"));
    }

    [Test]
    public void Transform_InvalidXml_ThrowsXmlException()
    {
        // Arrange
        MSXsltService service = new MSXsltService();
        const string xslt =
            """
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:template match="/"><result/></xsl:template>
            </xsl:stylesheet>
            """;

        // Act / Assert
        Assert.Throws<XmlException>(() => service.Transform("<document>", xslt));
    }

    [TestCase(null, "<xsl:stylesheet version='1.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'/>", "xml")]
    [TestCase("<document/>", null, "xslt")]
    public void Transform_NullArgument_ThrowsArgumentNullException(string? xml, string? xslt, string parameterName)
    {
        // Arrange
        MSXsltService service = new MSXsltService();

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
        MSXsltService service = new MSXsltService();
        const string xml = "<!DOCTYPE document [<!ELEMENT document ANY>]><document/>";
        const string xslt =
            """
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:output method="xml" omit-xml-declaration="yes"/>
              <xsl:template match="/"><xsl:copy-of select="document"/></xsl:template>
            </xsl:stylesheet>
            """;

        // Act / Assert
        Assert.Throws<XmlException>(() => service.Transform(xml, xslt));
    }
}
#endif
