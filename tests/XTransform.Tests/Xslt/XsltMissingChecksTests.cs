using System.IO;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P5-04: errors the XSLT 2.0 specification requires that the engine used to let pass.</summary>
[TestFixture]
internal sealed class XsltMissingChecksTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    private static string Sheet(string body, string attributes = "") =>
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"" + Xsl + "\" xmlns:my=\"urn:my\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" " + attributes + ">"
        + "<xsl:output omit-xml-declaration=\"yes\"/>" + body + "</xsl:stylesheet>";

    // Compiles and runs; returns the result text, or the error code of the XTransform exception that ended it.
    private static string Run(string stylesheet, string input = "<doc/>", QName? initialTemplate = null, QName? initialMode = null)
    {
        try
        {
            XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));
            XsltTransformer transformer = executable.CreateTransformer();
            transformer.InitialTemplate = initialTemplate;
            transformer.InitialMode = initialMode;
            StringWriter output = new StringWriter();
            using XmlReader? reader = initialTemplate is null ? XmlReader.Create(new StringReader(input)) : null;
            transformer.Transform(reader, output);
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

    // ── Parentless nodes: an element built in a sequence constructor has no document node above it ──

    [Test]
    public void Key_ContextNodeIsAParentlessElement_RaisesXTDE1270()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:key name=\"k\" match=\"*\" use=\"'a'\"/>"
            + "<xsl:template match=\"/\"><xsl:variable name=\"e\" as=\"element()\"><e/></xsl:variable>"
            + "<xsl:for-each select=\"$e\"><xsl:sequence select=\"key('k', 'a')\"/></xsl:for-each></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTDE1270"));
    }

    [Test]
    public void UnparsedEntityUri_ContextNodeIsAParentlessElement_RaisesXTDE1370()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"e\" as=\"element()\"><e/></xsl:variable>"
            + "<xsl:for-each select=\"$e\"><xsl:sequence select=\"unparsed-entity-uri('x')\"/></xsl:for-each></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTDE1370"));
    }

    [Test]
    public void AbsolutePath_ContextNodeIsAParentlessElement_RaisesXPDY0050()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"e\" as=\"element()\"><e><f/></e></xsl:variable>"
            + "<xsl:for-each select=\"$e\"><xsl:sequence select=\"/f\"/></xsl:for-each></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XPDY0050"));
    }

    [Test]
    public void Root_OfAParentlessElement_IsTheElement()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"e\" as=\"element()\"><e><f/></e></xsl:variable>"
            + "<xsl:value-of select=\"name(root($e/f))\"/>,<xsl:value-of select=\"count($e/ancestor::node())\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("e,0"));
    }

    [Test]
    public void AbsolutePath_ContextNodeInADocumentVariable_StillWorks()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"d\"><e><f/></e></xsl:variable>"
            + "<xsl:for-each select=\"$d\"><xsl:value-of select=\"count(/e/f)\"/></xsl:for-each></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("1"));
    }

    // ── Invocation ──

    [Test]
    public void Transform_InitialModeAndInitialTemplate_RaisesXTDE0047()
    {
        // Arrange
        string xslt = Sheet("<xsl:template name=\"main\"><out/></xsl:template><xsl:template match=\"*\" mode=\"m\"/>");

        // Act
        string result = Run(xslt, initialTemplate: new QName("main"), initialMode: new QName("m"));

        // Assert
        Assert.That(result, Is.EqualTo("XTDE0047"));
    }

    [Test]
    public void Transform_InitialModeOnlyNamedByAnAllModesRule_RaisesXTDE0045()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"doc\" mode=\"#all\"><out/></xsl:template>");

        // Act
        string result = Run(xslt, initialMode: new QName("other"));

        // Assert
        Assert.That(result, Is.EqualTo("XTDE0045"));
    }

    // ── Instructions ──

    [Test]
    public void ValueOf_NoSelectAndNoContent_RaisesXTSE0870()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTSE0870"));
    }

    [TestCase("<xsl:element name=\"a:foo\" namespace=\"http://www.w3.org/2000/xmlns/\"/>", "XTDE0835")]
    [TestCase("<xsl:element name=\"xmlns:foo\" namespace=\"urn:x\"/>", "XTDE0835")]
    [TestCase("<xsl:attribute name=\"a:foo\" namespace=\"http://www.w3.org/2000/xmlns/\">v</xsl:attribute>", "XTDE0865")]
    public void Constructor_UsesTheXmlnsNamespaceOrPrefix_RaisesAnError(string instruction, string code)
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><out>" + instruction + "</out></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo(code));
    }

    [Test]
    public void Number_LangIsNotALanguage_RaisesXTDE0030()
    {
        // Arrange
        string xslt = Sheet("<xsl:param name=\"lang\" select=\"42\"/><xsl:template match=\"/\"><xsl:number value=\"2\" lang=\"{$lang}\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTDE0030"));
    }

    [Test]
    public void Copy_OfADocumentNodeWithAnAttributeInTheBody_RaisesXTDE0420()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:copy><xsl:attribute name=\"x\">5</xsl:attribute></xsl:copy></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTDE0420"));
    }

    // ── Function declarations ──

    [TestCase("http://www.w3.org/2001/XMLSchema")]
    [TestCase("http://www.w3.org/2005/xpath-functions")]
    [TestCase("http://www.w3.org/1999/XSL/Transform")]
    public void Function_NamedInAReservedNamespace_RaisesXTSE0080(string uri)
    {
        // Arrange
        string xslt = Sheet("<xsl:function name=\"r:f\" xmlns:r=\"" + uri + "\"><xsl:sequence select=\"1\"/></xsl:function><xsl:template match=\"/\"/>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTSE0080"));
    }

    [TestCase("required=\"yes\"")]
    [TestCase("tunnel=\"no\"")]
    public void Function_ParameterWithAnAttributeOfTemplateParameters_RaisesXTSE0090(string attribute)
    {
        // Arrange
        string xslt = Sheet("<xsl:function name=\"my:f\"><xsl:param name=\"p\" " + attribute + "/><xsl:sequence select=\"1\"/></xsl:function><xsl:template match=\"/\"/>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTSE0090"));
    }

    [Test]
    public void Function_OverrideIsNotYesOrNo_RaisesXTSE0020()
    {
        // Arrange
        string xslt = Sheet("<xsl:function name=\"my:f\" override=\"c\"><xsl:sequence select=\"1\"/></xsl:function><xsl:template match=\"/\"/>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTSE0020"));
    }

    // ── XPath ──

    [TestCase("node-name()")]
    [TestCase("nilled()")]
    public void FunctionCall_ContextItemFormOfAnXPath30Function_RaisesXPST0017(string call)
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"" + call + "\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XPST0017"));
    }

    [Test]
    public void Path_StepUsesPositionAndLast_SeesItsInputPosition()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"//i/concat(position(), '/', last())\"/></xsl:template>");

        // Act
        string result = Run(xslt, "<r><i/><i/><i/></r>");

        // Assert
        Assert.That(result, Is.EqualTo("1/3 2/3 3/3"));
    }

    [Test]
    public void Path_StepDeliversNodesForOneItemAndAtomsForAnother_RaisesXPTY0018()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"//i/(if (position() = 2) then @* else string(@v))\"/></xsl:template>");

        // Act
        string result = Run(xslt, "<r><i v=\"1\"/><i v=\"2\"/><i v=\"3\"/></r>");

        // Assert
        Assert.That(result, Is.EqualTo("XPTY0018"));
    }

    [TestCase("$a lt $b")]
    [TestCase("$a ge $b")]
    public void ValueComparison_OrderOnGregorianPartialDates_RaisesXPTY0004(string comparison)
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"a\" select=\"xs:gYear('2004')\"/><xsl:variable name=\"b\" select=\"xs:gYear('2005')\"/>"
            + "<xsl:value-of select=\"" + comparison + "\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XPTY0004"));
    }

    [Test]
    public void ValueComparison_EqualityOnGregorianPartialDates_StillWorks()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"xs:gYear('2004') eq xs:gYear('2004')\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("true"));
    }

    [Test]
    public void InstanceOf_UnprefixedTypeNameWithNoDefaultNamespace_RaisesXPST0051()
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"'a' instance of string\"/></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XPST0051"));
    }

    [Test]
    public void InstanceOf_UnprefixedTypeNameWithXPathDefaultNamespace_FindsTheSchemaType()
    {
        // Arrange
        string xslt = Sheet(
            "<xsl:template match=\"/\"><xsl:value-of select=\"'a' instance of string\"/></xsl:template>",
            "xpath-default-namespace=\"http://www.w3.org/2001/XMLSchema\"");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("true"));
    }

    // ── use-when and function-available ──

    [TestCase("function-available('nope:f')")]
    [TestCase("function-available('my:f?')")]
    public void FunctionAvailable_NameIsNotAResolvableQName_RaisesXTDE1400InUseWhen(string expression)
    {
        // Arrange
        string xslt = Sheet("<xsl:template match=\"/\"><out><xsl:text use-when=\"" + expression + "\">x</xsl:text></out></xsl:template>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XTDE1400"));
    }

    [Test]
    public void UseWhen_TypeNameBeforeTheXPathDefaultNamespaceScope_RaisesXPST0051()
    {
        // Arrange: the xpath-default-namespace is on a different template, so it is not in scope for the use-when.
        string xslt = Sheet(
            "<xsl:template match=\"a\" xpath-default-namespace=\"http://www.w3.org/2001/XMLSchema\"/>"
            + "<xsl:template match=\"/\" use-when=\"'abc' instance of string\"/>");

        // Act / Assert
        Assert.That(Run(xslt), Is.EqualTo("XPST0051"));
    }
}
