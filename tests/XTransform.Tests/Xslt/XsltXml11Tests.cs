using System.IO;
using System.Text;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P5-06: XML 1.1 input and output.</summary>
[TestFixture]
internal sealed class XsltXml11Tests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    private static string Sheet(string outputVersion, string body) =>
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output method=\"xml\" omit-xml-declaration=\"yes\" version=\"" + outputVersion + "\"/>" + body + "</xsl:stylesheet>";

    // The result text, or the error code that ended the compile or the run.
    private static string Run(string stylesheet, string input)
    {
        try
        {
            XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));
            using MemoryStream output = new MemoryStream();
            using MemoryStream stream = new MemoryStream(new UTF8Encoding(false).GetBytes(input));
            executable.CreateTransformer().Transform(stream, output);
            return new UTF8Encoding(false).GetString(output.ToArray());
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

    private const string Xml11Source = "<?xml version=\"1.1\"?><doc><bell>&#7;</bell><nbh>&#131;</nbh></doc>";

    [Test]
    public void Xml11Source_ControlCharacterWrittenAsXml11_IsACharacterReference()
    {
        // Arrange
        string xslt = Sheet("1.1", "<xsl:template match=\"/\"><xsl:copy-of select=\"//bell\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt, Xml11Source), Is.EqualTo("<bell>&#x7;</bell>"));
    }

    [Test]
    public void Xml11Source_ControlCharacterWrittenAsXml10_RaisesSERE0006()
    {
        // Arrange
        string xslt = Sheet("1.0", "<xsl:template match=\"/\"><xsl:copy-of select=\"//bell\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt, Xml11Source), Is.EqualTo("SERE0006"));
    }

    [Test]
    public void Xml11Source_ControlCharacterInAnAttributeWrittenAsXml10_RaisesSERE0006()
    {
        // Arrange
        string xslt = Sheet("1.0", "<xsl:template match=\"/\"><out a=\"{//bell}\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt, Xml11Source), Is.EqualTo("SERE0006"));
    }

    [Test]
    public void Xml11Source_ControlCharacterInACommentWrittenAsXml10_RaisesSERE0006()
    {
        // Arrange
        string xslt = Sheet("1.0", "<xsl:template match=\"/\"><xsl:comment select=\"//bell\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt, Xml11Source), Is.EqualTo("SERE0006"));
    }

    [Test]
    public void Xml11Source_C1ControlCharacterWrittenAsXml10_IsWrittenAsItIs()
    {
        // Arrange: #x83 is allowed in XML 1.0, so only the BEL character of the source is an error.
        string xslt = Sheet("1.0", "<xsl:template match=\"/\"><xsl:copy-of select=\"//nbh\"/></xsl:template>");

        // Act
        string result = Run(xslt, Xml11Source);

        // Assert
        Assert.That(result, Is.EqualTo("<nbh>\u0083</nbh>"));
    }
}
