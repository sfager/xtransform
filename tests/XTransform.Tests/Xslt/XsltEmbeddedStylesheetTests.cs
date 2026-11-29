using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P4-02: a stylesheet module embedded in a document, named by a fragment identifier (XSLT 2.0 §3.7).</summary>
[TestFixture]
internal sealed class XsltEmbeddedStylesheetTests
{
    private const string Document =
        "<?xml version='1.0'?><?xml-stylesheet type='text/xsl' href='#style1'?>" +
        "<doc xmlns:foo='http://foo.example.com'><head>" +
        "<xsl:stylesheet id='style1' version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
        "<xsl:template match='doc'><out foo='{count(body/item)}'><xsl:value-of select='body/item[2]'/></out></xsl:template>" +
        "<xsl:template match='head'/></xsl:stylesheet>" +
        "<xsl:stylesheet id='style2' version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
        "<xsl:template match='doc'>second</xsl:template></xsl:stylesheet>" +
        "</head><body><item>a</item><item>b</item></body></doc>";

    [TestCase("style1", "<out xmlns:foo=\"http://foo.example.com\" foo=\"2\">b</out>")]
    [TestCase("style2", "second")]
    public void Compile_UriWithFragment_UsesTheElementWithThatId(string id, string expected)
    {
        // Arrange
        string path = Path.Combine(Path.GetTempPath(), "xtransform-embedded-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, Document, new UTF8Encoding(false));
        try
        {
            XsltExecutable executable = new XsltCompiler().Compile(new Uri(new Uri(path).AbsoluteUri + "#" + id));

            // Act
            string result;
            using (FileStream input = File.OpenRead(path))
            using (MemoryStream output = new MemoryStream())
            {
                executable.CreateTransformer().Transform(input, output);
                result = Encoding.UTF8.GetString(output.ToArray());
            }

            // Assert
            Assert.That(result, Does.Contain(expected));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void Compile_UriWithFragmentNamingNoElement_IsAStaticError()
    {
        // Arrange
        string path = Path.Combine(Path.GetTempPath(), "xtransform-embedded-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, Document, new UTF8Encoding(false));
        try
        {
            // Act
            XTransformException? ex = Assert.Catch<XTransformException>(() => new XsltCompiler().Compile(new Uri(new Uri(path).AbsoluteUri + "#nosuch")));

            // Assert
            Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTSE0010));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
