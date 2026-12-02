using System.IO;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Compat;

/// <summary>P5-02: XsltCompilerOptions.AllowDocumentFunction.</summary>
[TestFixture]
internal sealed class XsltCompilerOptionsDocumentTests
{
    private const string Stylesheet =
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">"
        + "<xsl:template match=\"/\"><out><xsl:value-of select=\"count(document('file:///does-not-exist.xml'))\"/></out></xsl:template>"
        + "</xsl:stylesheet>";

    private static string Run(bool allowDocument)
    {
        XsltExecutable executable = new XsltCompiler(new XsltCompilerOptions { AllowDocumentFunction = allowDocument })
            .Compile(new StringReader(Stylesheet));
        XsltTransformer transformer = executable.CreateTransformer();
        StringWriter output = new StringWriter();
        using XmlReader input = XmlReader.Create(new StringReader("<r/>"));
        transformer.Transform(input, output);
        return output.ToString();
    }

    [Test]
    public void Transform_DocumentFunctionAllowedByDefault_RunsAndFindsNothing()
    {
        // Arrange / Act
        string result = Run(allowDocument: true);

        // Assert: the missing resource gives an empty sequence, no error.
        Assert.That(result, Does.Contain("0"));
    }

    [Test]
    public void Transform_DocumentFunctionNotAllowed_RaisesFOER0000()
    {
        // Arrange / Act
        XsltDynamicException? ex = Assert.Throws<XsltDynamicException>(() => Run(allowDocument: false));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XPathErrors.FOER0000));
    }
}
