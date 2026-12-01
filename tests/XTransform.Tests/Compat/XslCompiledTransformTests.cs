using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;
using NUnit.Framework;
using XslCompiledTransform = XTransform.Compat.XslCompiledTransform;
using XTransform.Xdm;

namespace XTransform.Tests.Compat;

/// <summary>P5-02: the XslCompiledTransform drop-in.</summary>
[TestFixture]
internal sealed class XslCompiledTransformTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";
    private const string ExtensionNamespace = "urn:test-extension";

    private static XPathDocument Document(string xml)
    {
        using XmlReader reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return new XPathDocument(reader);
    }

    private static string Sheet(string body, string extraNamespaces = "") =>
        "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"" + Xsl + "\" " + extraNamespaces + ">"
        + "<xsl:output method=\"xml\" omit-xml-declaration=\"yes\"/>" + body + "</xsl:stylesheet>";

    private static XslCompiledTransform Load(string stylesheet, XsltSettings? settings = null, XmlResolver? resolver = null)
    {
        XslCompiledTransform transform = new XslCompiledTransform();
        using XmlReader reader = XmlReader.Create(new StringReader(stylesheet));
        transform.Load(reader, settings, resolver);
        return transform;
    }

    private static string Run(XslCompiledTransform transform, string xml, XsltArgumentList? arguments = null, XmlResolver? documentResolver = null)
    {
        using XmlReader input = XmlReader.Create(new StringReader(xml));
        StringWriter output = new StringWriter();
        if (documentResolver is null)
        {
            transform.Transform(input, arguments, output);
            return output.ToString();
        }

        // Only the XmlWriter forms of Transform take a document resolver, as in the framework.
        using (XmlWriter writer = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            transform.Transform(input, arguments, writer, documentResolver);
        }

        return output.ToString();
    }

    // ── Load and Transform ──────────────────────────────────────────────────

    [Test]
    public void Transform_XmlReaderToTextWriter_ReturnsResult()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"><out><xsl:value-of select=\"count(//i)\"/></out></xsl:template>"));

        // Act
        string result = Run(transform, "<r><i/><i/><i/></r>");

        // Assert
        Assert.That(result, Is.EqualTo("<out>3</out>"));
    }

    [Test]
    public void Transform_BeforeLoad_ThrowsInvalidOperationException()
    {
        // Arrange
        XslCompiledTransform transform = new XslCompiledTransform();

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => Run(transform, "<r/>"));
    }

    [Test]
    public void Transform_ToXmlWriter_WritesResultThroughTheWriter()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"><out a=\"1\"/></xsl:template>"));
        StringWriter text = new StringWriter();

        // Act
        using (XmlWriter writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true }))
        using (XmlReader input = XmlReader.Create(new StringReader("<r/>")))
        {
            transform.Transform(input, writer);
        }

        // Assert
        Assert.That(text.ToString(), Is.EqualTo("<out a=\"1\" />"));
    }

    [Test]
    public void Transform_ToStream_WritesUtf8WithByteOrderMark()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"><out>é</out></xsl:template>"));
        MemoryStream stream = new MemoryStream();

        // Act
        using (XmlReader input = XmlReader.Create(new StringReader("<r/>")))
        {
            transform.Transform(input, null, stream);
        }

        // Assert
        // The framework writes the byte order mark of Encoding.UTF8 (EF BB BF) to a stream; checked against XslCompiledTransform.
        byte[] bytes = stream.ToArray();
        Assert.That(bytes.AsSpan(0, 3).ToArray(), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
        Assert.That(new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3), Is.EqualTo("<out>é</out>"));
    }

    [Test]
    public void Transform_FromNavigableDocument_ReturnsResult()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"><out><xsl:value-of select=\"/r\"/></out></xsl:template>"));
        XPathDocument document = Document("<r>text</r>");
        StringWriter output = new StringWriter();

        // Act
        transform.Transform(document, null, output);

        // Assert
        Assert.That(output.ToString(), Is.EqualTo("<out>text</out>"));
    }

    [Test]
    public void Transform_UriToFile_WritesTheFile()
    {
        // Arrange
        string dir = Path.Combine(Path.GetTempPath(), "xt-compat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string stylesheet = Path.Combine(dir, "s.xsl");
            string input = Path.Combine(dir, "in.xml");
            string results = Path.Combine(dir, "out.xml");
            File.WriteAllText(stylesheet, Sheet("<xsl:template match=\"/\"><out><xsl:value-of select=\"/r\"/></out></xsl:template>"));
            File.WriteAllText(input, "<r>file</r>");
            XslCompiledTransform transform = new XslCompiledTransform();

            // Act
            transform.Load(stylesheet);
            transform.Transform(input, results);

            // Assert
            Assert.That(File.ReadAllText(results), Is.EqualTo("<out>file</out>"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ── Errors ──────────────────────────────────────────────────────────────

    [Test]
    public void Load_StylesheetWithStaticError_ThrowsXsltCompileExceptionWithEngineError()
    {
        // Arrange
        XslCompiledTransform transform = new XslCompiledTransform();
        using XmlReader reader = XmlReader.Create(new StringReader(Sheet("<xsl:template match=\"/\"><xsl:bogus/></xsl:template>")));

        // Act
        XsltCompileException? ex = Assert.Throws<XsltCompileException>(() => transform.Load(reader));

        // Assert
        Assert.That(ex!.InnerException, Is.InstanceOf<XsltStaticException>());
    }

    [Test]
    public void Transform_DynamicError_ThrowsXsltExceptionWithEngineErrorCode()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"><xsl:message terminate=\"yes\">stop</xsl:message></xsl:template>"));

        // Act
        XsltException? ex = Assert.Throws<XsltException>(() => Run(transform, "<r/>"));

        // Assert
        Assert.That(ex!.InnerException, Is.InstanceOf<XTransformException>());
    }

    [Test]
    public void Load_EnableScriptWithScriptBlock_ThrowsNotSupportedException()
    {
        // Arrange
        XslCompiledTransform transform = new XslCompiledTransform();
        using XmlReader reader = XmlReader.Create(new StringReader(Sheet(
            "<msxsl:script language=\"C#\" implements-prefix=\"u\">public string F(){return \"x\";}</msxsl:script><xsl:template match=\"/\"/>",
            "xmlns:msxsl=\"urn:schemas-microsoft-com:xslt\" xmlns:u=\"urn:u\"")));

        // Act / Assert
        Assert.Throws<NotSupportedException>(() => transform.Load(reader, new XsltSettings(false, true), null));
    }

    [Test]
    public void Load_EnableScriptWithoutScriptBlock_Loads()
    {
        // Arrange: applications often pass XsltSettings.TrustedXslt for every stylesheet; the framework only objects to a script block.
        XslCompiledTransform transform = new XslCompiledTransform();
        using XmlReader reader = XmlReader.Create(new StringReader(Sheet("<xsl:template match=\"/\"/>")));

        // Act / Assert
        Assert.DoesNotThrow(() => transform.Load(reader, XsltSettings.TrustedXslt, null));
    }

    // ── Parameters ──────────────────────────────────────────────────────────

    [Test]
    public void Transform_StringAndNumberParameters_ReachTheStylesheet()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet(
            "<xsl:param name=\"s\"/><xsl:param name=\"n\"/>"
            + "<xsl:template match=\"/\"><out><xsl:value-of select=\"$s\"/>-<xsl:value-of select=\"$n + 1\"/></out></xsl:template>"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("s", string.Empty, "hello");
        arguments.AddParam("n", string.Empty, 5);

        // Act
        string result = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(result, Is.EqualTo("<out>hello-6</out>"));
    }

    [Test]
    public void Transform_NodeSetParameter_IsUsableAsNodes()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet(
            "<xsl:param name=\"p\"/><xsl:template match=\"/\"><out><xsl:value-of select=\"$p/a/b\"/></out></xsl:template>"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("p", string.Empty, Document("<a><b>deep</b></a>").CreateNavigator()!);

        // Act
        string result = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(result, Is.EqualTo("<out>deep</out>"));
    }

    // ── Extension objects and msxsl:node-set ────────────────────────────────

    // The members are instance methods on purpose: extension objects are bound by their public instance methods.
#pragma warning disable CA1822
    private sealed class Extension
    {
        public string Shout(string text) => text.ToUpperInvariant() + "!";

        public double Twice(double number) => number * 2;

        public string Kind(string value) => "string";

        public string Kind(double value) => "number";

        public string Kind(bool value) => "bool";

        public int Count(XPathNodeIterator nodes) => nodes.Count;

        public string Names(XPathNodeIterator nodes)
        {
            StringBuilder names = new StringBuilder();
            while (nodes.MoveNext())
            {
                names.Append(nodes.Current!.Name).Append(',');
            }

            return names.ToString();
        }

        public bool IsEmpty(string text) => text.Length == 0;

        public int Len(string text) => text.Length;

        public string FromNumber(double number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public string Obj(object? value) => value is null ? "null" : value is XPathNodeIterator ? "NodeIterator" : value.GetType().Name;

        public XPathNavigator Wrap(string text) => Document("<w>" + text + "</w>").CreateNavigator();
    }

    private static string UseExtension(string expression) =>
        Sheet("<xsl:template match=\"/\"><out><xsl:copy-of select=\"" + expression + "\"/></out></xsl:template>", "xmlns:e=\"" + ExtensionNamespace + "\" exclude-result-prefixes=\"e\"");

    [TestCase("e:Shout('hi')", "<out>HI!</out>")]
    [TestCase("e:Twice(21)", "<out>42</out>")]
    [TestCase("e:Kind('x')", "<out>string</out>")]
    [TestCase("e:Kind(3)", "<out>number</out>")]
    [TestCase("e:Kind(true())", "<out>bool</out>")]
    [TestCase("e:Count(//i)", "<out>2</out>")]
    [TestCase("e:Names(/r/*)", "<out>i,i,j,</out>")]
    [TestCase("e:Wrap('x')", "<out><w>x</w></out>")]
    public void Transform_ExtensionObject_CallsItsMethods(string expression, string expected)
    {
        // Arrange
        XslCompiledTransform transform = Load(UseExtension(expression));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddExtensionObject(ExtensionNamespace, new Extension());

        // Act
        string result = Run(transform, "<r><i/><i/><j/></r>", arguments);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Transform_StylesheetUsingExtensionFunction_LoadsWithoutTheObject()
    {
        // Arrange / Act
        XslCompiledTransform transform = Load(UseExtension("e:Shout('hi')"));

        // Assert: the unknown function is only an error when there is no object at Transform time.
        XsltException? ex = Assert.Throws<XsltException>(() => Run(transform, "<r/>"));
        Assert.That(ex!.InnerException, Is.InstanceOf<XTransformException>());
        Assert.That(((XTransformException)ex.InnerException!).ErrorCode, Is.EqualTo(XPathErrors.XPST0017));
    }

    [Test]
    public void Transform_SameExtensionObjectTwice_GivesTheSameResult()
    {
        // Arrange
        XslCompiledTransform transform = Load(UseExtension("e:Shout('a')"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddExtensionObject(ExtensionNamespace, new Extension());

        // Act
        string one = Run(transform, "<r/>", arguments);
        string two = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(one, Is.EqualTo("<out>A!</out>"));
        Assert.That(two, Is.EqualTo(one));
    }

    [Test]
    public void Transform_MsxslNodeSet_ReturnsTheFragmentAsNodes()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet(
            "<xsl:template match=\"/\"><xsl:variable name=\"f\"><a>1</a><a>2</a></xsl:variable>"
            + "<out><xsl:value-of select=\"count(msxsl:node-set($f)/a)\"/></out></xsl:template>",
            "xmlns:msxsl=\"urn:schemas-microsoft-com:xslt\" exclude-result-prefixes=\"msxsl\""));

        // Act
        string result = Run(transform, "<r/>");

        // Assert
        Assert.That(result, Is.EqualTo("<out>2</out>"));
    }

    // ── document() ──────────────────────────────────────────────────────────

    private static string DocumentSheet() =>
        Sheet("<xsl:param name=\"uri\"/><xsl:template match=\"/\"><out><xsl:value-of select=\"document($uri)/d\"/></out></xsl:template>");

    [Test]
    public void Transform_DocumentFunctionWithDefaultSettings_ThrowsXsltException()
    {
        // Arrange
        XslCompiledTransform transform = Load(DocumentSheet());
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("uri", string.Empty, "file:///nowhere.xml");

        // Act
        XsltException? ex = Assert.Throws<XsltException>(() => Run(transform, "<r/>", arguments, new XmlUrlResolver()));

        // Assert
        Assert.That(((XTransformException)ex!.InnerException!).ErrorCode, Is.EqualTo(XPathErrors.FOER0000));
    }

    [Test]
    public void Transform_DocumentFunctionEnabledWithResolver_LoadsTheDocument()
    {
        // Arrange
        string file = Path.Combine(Path.GetTempPath(), "xt-compat-doc-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(file, "<d>loaded</d>");
        try
        {
            XslCompiledTransform transform = Load(DocumentSheet(), new XsltSettings(true, false));
            XsltArgumentList arguments = new XsltArgumentList();
            arguments.AddParam("uri", string.Empty, new Uri(file).AbsoluteUri);

            // Act
            string result = Run(transform, "<r/>", arguments, new XmlUrlResolver());

            // Assert
            Assert.That(result, Is.EqualTo("<out>loaded</out>"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Test]
    public void Transform_DocumentFunctionEnabledWithoutResolver_ReadsLocalFiles()
    {
        // Arrange
        string file = Path.Combine(Path.GetTempPath(), "xt-compat-doc-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(file, "<d>loaded</d>");
        try
        {
            XslCompiledTransform transform = Load(DocumentSheet(), new XsltSettings(true, false));
            XsltArgumentList arguments = new XsltArgumentList();
            arguments.AddParam("uri", string.Empty, new Uri(file).AbsoluteUri);

            // Act: with no resolver the framework uses an XmlUrlResolver (checked against XslCompiledTransform); here local files only.
            string result = Run(transform, "<r/>", arguments);

            // Assert
            Assert.That(result, Is.EqualTo("<out>loaded</out>"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    // ── OutputSettings ──────────────────────────────────────────────────────

    [Test]
    public void OutputSettings_AfterLoad_ReflectsXslOutput()
    {
        // Arrange
        XslCompiledTransform transform = Load(
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output indent=\"yes\" omit-xml-declaration=\"yes\" encoding=\"iso-8859-1\"/>"
            + "<xsl:template match=\"/\"/></xsl:stylesheet>");

        // Act
        XmlWriterSettings? settings = transform.OutputSettings;

        // Assert
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!.Indent, Is.True);
        Assert.That(settings.OmitXmlDeclaration, Is.True);
        Assert.That(settings.Encoding.CodePage, Is.EqualTo(28591));
    }

    [Test]
    public void OutputSettings_DefaultStylesheet_IsUtf8NotIndented()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"/>"));

        // Act
        XmlWriterSettings? settings = transform.OutputSettings;

        // Assert: as reported by XslCompiledTransform for the same stylesheet.
        Assert.That(settings!.Indent, Is.False);
        Assert.That(settings.OmitXmlDeclaration, Is.True);
        Assert.That(settings.Encoding.WebName, Is.EqualTo("utf-8"));
        Assert.That(settings.ConformanceLevel, Is.EqualTo(ConformanceLevel.Auto));
    }

    [Test]
    public void OutputSettings_TextMethod_KeepsXmlDeclarationSettingAndUtf8()
    {
        // Arrange
        XslCompiledTransform transform = Load(
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"" + Xsl + "\"><xsl:output method=\"text\"/><xsl:template match=\"/\"/></xsl:stylesheet>");

        // Act
        XmlWriterSettings? settings = transform.OutputSettings;

        // Assert: as reported by XslCompiledTransform for the same stylesheet.
        Assert.That(settings!.Indent, Is.False);
        Assert.That(settings.OmitXmlDeclaration, Is.False);
        Assert.That(settings.Encoding.WebName, Is.EqualTo("utf-8"));
    }

    // ── Behaviour checked against System.Xml.Xsl.XslCompiledTransform (.NET Framework 4.x, Windows PowerShell 5.1, 2026-11-30) ──

    private static string Compact(string xml) => xml.Replace(" />", "/>");

    [Test]
    public void Transform_StringNumberAndBooleanParameters_ConvertAsInXslt10()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet(
            "<xsl:param name=\"s\"/><xsl:param name=\"n\"/><xsl:param name=\"b\"/>"
            + "<xsl:template match=\"/\"><o s=\"{$s}\" n=\"{$n + 1}\" b=\"{boolean($b)}\" t=\"{string($b)}\"/></xsl:template>"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("s", string.Empty, "x");
        arguments.AddParam("n", string.Empty, 5);
        arguments.AddParam("b", string.Empty, true);

        // Act
        string result = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(Compact(result), Is.EqualTo("<o s=\"x\" n=\"6\" b=\"true\" t=\"true\"/>"));
    }

    [Test]
    public void Transform_DoubleParameter_KeepsItsFraction()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:param name=\"n\"/><xsl:template match=\"/\"><o n=\"{$n}\" m=\"{$n * 2}\"/></xsl:template>"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("n", string.Empty, 2.5);

        // Act
        string result = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(Compact(result), Is.EqualTo("<o n=\"2.5\" m=\"5\"/>"));
    }

    [Test]
    public void Transform_NavigatorParameter_ActsAsNodeSet()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet(
            "<xsl:param name=\"p\"/><xsl:template match=\"/\"><o c=\"{count($p//b)}\" v=\"{$p//b[1]}\"/></xsl:template>"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("p", string.Empty, Document("<a><b>1</b><b>2</b></a>").CreateNavigator()!);

        // Act
        string result = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(Compact(result), Is.EqualTo("<o c=\"2\" v=\"1\"/>"));
    }

    [Test]
    public void Transform_ParameterTheStylesheetDoesNotDeclare_IsIgnored()
    {
        // Arrange
        XslCompiledTransform transform = Load(Sheet("<xsl:template match=\"/\"><o/></xsl:template>"));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("undeclared", string.Empty, "x");

        // Act
        string result = Run(transform, "<r/>", arguments);

        // Assert
        Assert.That(Compact(result), Is.EqualTo("<o/>"));
    }

    [TestCase("e:IsEmpty('')", "<out>true</out>")]
    [TestCase("e:Len('abc')", "<out>3</out>")]
    [TestCase("e:FromNumber(1.5)", "<out>1.5</out>")]
    [TestCase("e:FromNumber(2)", "<out>2</out>")]
    [TestCase("e:FromNumber(1 div 0)", "<out>Infinity</out>")]
    [TestCase("e:Obj('s')", "<out>String</out>")]
    [TestCase("e:Obj(1)", "<out>Double</out>")]
    [TestCase("e:Obj(true())", "<out>Boolean</out>")]
    [TestCase("e:Obj(//i)", "<out>NodeIterator</out>")]
    [TestCase("e:Obj(/nothing)", "<out>NodeIterator</out>")]
    public void Transform_ExtensionObjectArgumentTypes_AreThoseOfXPath10(string expression, string expected)
    {
        // Arrange
        XslCompiledTransform transform = Load(UseExtension(expression));
        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddExtensionObject(ExtensionNamespace, new Extension());

        // Act
        string result = Run(transform, "<r><i/><i/><j/></r>", arguments);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Transform_StylesheetErrorAndRunError_AreXsltExceptions()
    {
        // Arrange
        XslCompiledTransform transform = new XslCompiledTransform();
        using XmlReader bad = XmlReader.Create(new StringReader(Sheet("<xsl:template match=\"/\"><xsl:bogus/></xsl:template>")));

        // Act / Assert: the framework throws XslLoadException and XslTransformException, both XsltException.
        Assert.Catch<XsltException>(() => transform.Load(bad));
        Assert.Catch<XsltException>(() => Run(Load(Sheet("<xsl:template match=\"/\"><xsl:message terminate=\"yes\">stop</xsl:message></xsl:template>")), "<r/>"));
    }

    private sealed class MemoryResolver : XmlResolver
    {
        private readonly string _tag;

        public MemoryResolver(string tag)
        {
            _tag = tag;
        }

        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            absoluteUri.Scheme == "urn" ? new MemoryStream(Encoding.UTF8.GetBytes("<d>from-" + _tag + ":" + absoluteUri.AbsolutePath + "</d>")) : null;
    }

    private static string MemoryDocumentSheet() =>
        Sheet("<xsl:template match=\"/\"><out><xsl:value-of select=\"document('urn:mem:x')/d\"/></out></xsl:template>");

    [Test]
    public void Transform_DocumentResolverGivenToTransform_IsUsedForDocument()
    {
        // Arrange
        XslCompiledTransform transform = Load(MemoryDocumentSheet(), new XsltSettings(true, false), new MemoryResolver("A"));

        // Act: the resolver given to Load is for include and import, so only the one given to Transform serves document().
        string result = Run(transform, "<r/>", null, new MemoryResolver("B"));

        // Assert
        Assert.That(result, Is.EqualTo("<out>from-B:mem:x</out>"));
    }

    [Test]
    public void Transform_DocumentFunctionWithDefaultSettingsAndResolver_ThrowsXsltException()
    {
        // Arrange
        XslCompiledTransform transform = Load(MemoryDocumentSheet());

        // Act / Assert
        Assert.Throws<XsltException>(() => Run(transform, "<r/>", null, new MemoryResolver("B")));
    }

    [Test]
    public void OutputSettings_BeforeLoad_IsNull()
    {
        // Arrange / Act / Assert
        Assert.That(new XslCompiledTransform().OutputSettings, Is.Null);
    }
}
