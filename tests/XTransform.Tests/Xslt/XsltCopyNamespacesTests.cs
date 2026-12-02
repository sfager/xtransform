using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P5-09: xsl:copy copies the namespaces in scope; a stylesheet's external entities are read only on request.</summary>
[TestFixture]
internal sealed class XsltCopyNamespacesTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    private static string Run(string stylesheet, string input, XsltCompilerOptions? options = null)
    {
        try
        {
            XsltExecutable executable = new XsltCompiler(options).Compile(new StringReader(stylesheet), new Uri("file:///virtual/style.xsl"));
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

    private static string Identity(string copyAttributes) =>
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output omit-xml-declaration=\"yes\"/>" +
        "<xsl:template match=\"/\"><xsl:apply-templates/></xsl:template>" +
        "<xsl:template match=\"*\"><xsl:copy" + copyAttributes + "><xsl:copy-of select=\"@*\"/><xsl:apply-templates/></xsl:copy></xsl:template></xsl:stylesheet>";

    private const string Source = "<iso:r xmlns:iso=\"urn:iso\" xmlns=\"urn:d\" xmlns:unused=\"urn:u\"><iso:t/><x/></iso:r>";

    [Test]
    public void Copy_Element_KeepsTheNamespacesInScopeThatItsNameDoesNotUse()
    {
        // Arrange / Act
        string result = Run(Identity(string.Empty), Source);

        // Assert: the unused default and "unused" declarations stay on the root, as the data model has them.
        Assert.That(result, Does.StartWith("<iso:r xmlns:iso=\"urn:iso\""));
        Assert.That(result, Does.Contain("xmlns=\"urn:d\""));
        Assert.That(result, Does.Contain("xmlns:unused=\"urn:u\""));
    }

    [Test]
    public void Copy_ElementInTheMiddleOfATree_GetsTheNamespacesOfItsAncestors()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output omit-xml-declaration=\"yes\"/>" +
            "<xsl:template match=\"/\"><xsl:apply-templates select=\"//*[local-name()='x']\"/></xsl:template>" +
            "<xsl:template match=\"*\"><xsl:copy/></xsl:template></xsl:stylesheet>";

        // Act
        string result = Run(stylesheet, Source);

        // Assert
        Assert.That(result, Does.Contain("xmlns=\"urn:d\""));
        Assert.That(result, Does.Contain("xmlns:iso=\"urn:iso\""));
        Assert.That(result, Does.Contain("xmlns:unused=\"urn:u\""));
    }

    [Test]
    public void Copy_WithCopyNamespacesNo_KeepsOnlyTheNamespacesTheNamesNeed()
    {
        // Arrange / Act
        string result = Run(Identity(" copy-namespaces=\"no\""), Source);

        // Assert
        Assert.That(result, Does.Contain("xmlns:iso=\"urn:iso\""));
        Assert.That(result, Does.Not.Contain("xmlns:unused"));
    }

    // ── External entities of a stylesheet ─────────────────────────────────────

    private sealed class MemoryResolver : IResourceResolver
    {
        public Stream? Open(Uri uri) =>
            uri.AbsoluteUri == "file:///virtual/entities.ent"
                ? new MemoryStream(Encoding.UTF8.GetBytes("<!ENTITY greeting \"hello\">"))
                : null;
    }

    private const string WithEntity =
        "<!DOCTYPE xsl:stylesheet [<!ENTITY % shared SYSTEM \"entities.ent\">%shared;]>" +
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output omit-xml-declaration=\"yes\"/>" +
        "<xsl:template match=\"/\"><out>&greeting;</out></xsl:template></xsl:stylesheet>";

    [Test]
    public void Compile_ExternalEntityInTheStylesheet_IsNotReadByDefault()
    {
        // Arrange / Act
        string result = Run(WithEntity, "<d/>", new XsltCompilerOptions { ResourceResolver = new MemoryResolver() });

        // Assert: the entity is undeclared, so the stylesheet is not well-formed.
        Assert.That(result, Is.EqualTo(XsltErrors.XTSE0010.LocalName));
    }

    [Test]
    public void Compile_ExternalEntityInTheStylesheet_IsReadWhenAllowed()
    {
        // Arrange / Act
        string result = Run(WithEntity, "<d/>", new XsltCompilerOptions { ResourceResolver = new MemoryResolver(), AllowExternalEntities = true });

        // Assert
        Assert.That(result, Is.EqualTo("<out>hello</out>"));
    }

    [Test]
    public void Transform_ExternalEntityInTheSourceDocument_IsNeverRead()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output omit-xml-declaration=\"yes\"/>" +
            "<xsl:template match=\"/\"><out><xsl:value-of select=\"/d\"/></out></xsl:template></xsl:stylesheet>";
        string source = "<!DOCTYPE d [<!ENTITY % shared SYSTEM \"entities.ent\">%shared;]><d>&greeting;</d>";

        // Act
        System.Xml.XmlException? ex = Assert.Throws<System.Xml.XmlException>(() => Run(stylesheet, source, new XsltCompilerOptions { ResourceResolver = new MemoryResolver(), AllowExternalEntities = true }));

        // Assert: the option concerns stylesheets only; the entity of the source document stays undeclared.
        Assert.That(ex!.Message, Does.Contain("greeting"));
    }
}
