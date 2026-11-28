using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>P4-16: xsl:message, xsl:result-document and the run warnings.</summary>
[TestFixture]
public sealed class XsltMessageAndResultDocumentTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    private sealed class MemoryHandler : IResultDocumentHandler
    {
        public Dictionary<string, MemoryStream> Documents { get; } = new Dictionary<string, MemoryStream>();

        public List<string> Closed { get; } = new List<string>();

        public Stream Open(Uri href)
        {
            MemoryStream stream = new MemoryStream();
            Documents[href.AbsoluteUri] = stream;
            return stream;
        }

        public void Close(Uri href, Stream stream) => Closed.Add(href.AbsoluteUri);

        public string Text(string absoluteUri) => Encoding.UTF8.GetString(Documents[absoluteUri].ToArray());
    }

    // ── xsl:message ─────────────────────────────────────────────────────────

    [Test]
    public void Message_SelectAndContent_AreDeliveredAsOneDocumentAndTheResultIsUnchanged()
    {
        // Arrange
        List<XsltMessage> messages = new List<XsltMessage>();

        // Act
        string result = Run(
            "<xsl:template match='/'><out><xsl:message select=\"'a', 'b'\">c<x/>d</xsl:message>ok</out></xsl:template>",
            configure: t => t.MessageListener = messages.Add);

        // Assert
        Assert.That(result, Is.EqualTo("<out>ok</out>"));
        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0].Text, Is.EqualTo("a bcd"));
        Assert.That(messages[0].Terminate, Is.False);
        Assert.That(messages[0].Content.Count, Is.EqualTo(1));
    }

    [Test]
    public void Message_FunctionReturningAnElement_IsDelivered()
    {
        // Arrange
        List<XsltMessage> messages = new List<XsltMessage>();

        // Act
        Run(
            "<xsl:template match='/'><xsl:message select='my:f()'/></xsl:template>" +
            "<xsl:function name='my:f'><a>text</a></xsl:function>",
            configure: t => t.MessageListener = messages.Add
            );

        // Assert
        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0].Text, Is.EqualTo("text"));
    }

    [Test]
    public void Message_WithoutAListener_IsDiscarded()
    {
        // Act
        string result = Run("<xsl:template match='/'><xsl:message>lost</xsl:message>done</xsl:template>");

        // Assert
        Assert.That(result, Is.EqualTo("done"));
    }

    [TestCase("yes")]
    [TestCase("true")]
    [TestCase("1")]
    public void Message_TerminateYes_DeliversTheMessageThenRaisesXTMM9000(string terminate)
    {
        // Arrange
        List<XsltMessage> messages = new List<XsltMessage>();

        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:message terminate='{/d/@t}'>stop</xsl:message>after</xsl:template>",
            input: "<d t='" + terminate + "'/>",
            configure: t => t.MessageListener = messages.Add));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTMM9000));
        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0].Terminate, Is.True);
        Assert.That(messages[0].Text, Is.EqualTo("stop"));
    }

    [Test]
    public void Message_TerminateYesWithoutAListener_StillTerminates()
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:message terminate='yes'/></xsl:template>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTMM9000));
    }

    [Test]
    public void Message_TerminateFromAnAttributeValueTemplate_IsEvaluatedAtRunTime()
    {
        // Arrange
        List<XsltMessage> messages = new List<XsltMessage>();

        // Act
        string result = Run(
            "<xsl:template match='/'><xsl:message terminate='{/d/@t}'>m</xsl:message>ok</xsl:template>",
            input: "<d t='no'/>",
            configure: t => t.MessageListener = messages.Add);

        // Assert
        Assert.That(result, Is.EqualTo("ok"));
        Assert.That(messages, Has.Count.EqualTo(1));
    }

    [Test]
    public void Message_InvalidTerminate_RaisesXTDE0030()
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:message terminate='{/d/@t}'/></xsl:template>",
            input: "<d t='maybe'/>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTDE0030));
    }

    // ── xsl:result-document ─────────────────────────────────────────────────

    [Test]
    public void ResultDocument_Href_ResolvesAgainstTheBaseOutputUriAndGoesToTheHandler()
    {
        // Arrange
        MemoryHandler handler = new MemoryHandler();

        // Act
        string result = Run(
            "<xsl:template match='/'><out>main</out><xsl:result-document href='sub/a.xml'><a>secondary</a></xsl:result-document></xsl:template>",
            configure: t =>
            {
                t.BaseOutputUri = new Uri("file:///c:/out/main.xml");
                t.ResultDocumentHandler = handler;
            });

        // Assert
        Assert.That(result, Is.EqualTo("<out>main</out>"));
        Assert.That(handler.Text("file:///c:/out/sub/a.xml"), Is.EqualTo("<a>secondary</a>"));
        Assert.That(handler.Closed, Has.Count.EqualTo(1));
        Assert.That(handler.Closed[0], Is.EqualTo("file:///c:/out/sub/a.xml"));
    }

    [Test]
    public void ResultDocument_Href_IsAnAttributeValueTemplate()
    {
        // Arrange
        MemoryHandler handler = new MemoryHandler();

        // Act
        Run(
            "<xsl:template match='/'><xsl:for-each select='/d/i'><xsl:result-document href='{.}.xml'><v><xsl:value-of select='.'/></v></xsl:result-document></xsl:for-each></xsl:template>",
            input: "<d><i>one</i><i>two</i></d>",
            configure: t =>
            {
                t.BaseOutputUri = new Uri("file:///c:/out/main.xml");
                t.ResultDocumentHandler = handler;
            });

        // Assert
        Assert.That(handler.Text("file:///c:/out/one.xml"), Is.EqualTo("<v>one</v>"));
        Assert.That(handler.Text("file:///c:/out/two.xml"), Is.EqualTo("<v>two</v>"));
    }

    [Test]
    public void ResultDocument_Format_SelectsANamedOutputAndTheAttributesAdjustIt()
    {
        // Arrange
        MemoryHandler handler = new MemoryHandler();

        // Act
        Run(
            "<xsl:output name='plain' method='text'/>" +
            "<xsl:template match='/'>" +
            "<xsl:result-document href='a.txt' format='plain'><xsl:text>hello</xsl:text></xsl:result-document>" +
            "<xsl:result-document href='b.xml' omit-xml-declaration='no' standalone='yes'><b/></xsl:result-document>" +
            "</xsl:template>",
            configure: t =>
            {
                t.BaseOutputUri = new Uri("file:///c:/out/main.xml");
                t.ResultDocumentHandler = handler;
            });

        // Assert
        Assert.That(handler.Text("file:///c:/out/a.txt"), Is.EqualTo("hello"));
        Assert.That(handler.Text("file:///c:/out/b.xml"), Does.StartWith("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>").And.EndWith("<b />").Or.EndWith("<b/>"));
    }

    [Test]
    public void ResultDocument_UnknownFormat_RaisesXTDE1460()
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:result-document href='a.xml' format='nope'><a/></xsl:result-document></xsl:template>",
            configure: t => t.ResultDocumentHandler = new MemoryHandler()));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTDE1460));
    }

    [Test]
    public void ResultDocument_TheSameUriTwice_RaisesXTDE1490()
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:result-document href='a.xml'><a/></xsl:result-document><xsl:result-document href='a.xml'><b/></xsl:result-document></xsl:template>",
            configure: t =>
            {
                t.BaseOutputUri = new Uri("file:///c:/out/main.xml");
                t.ResultDocumentHandler = new MemoryHandler();
            }));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTDE1490));
    }

    [Test]
    public void ResultDocument_WithoutHrefAndContentOutsideIt_RaisesXTDE1490()
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:result-document><a/></xsl:result-document><b/></xsl:template>"));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTDE1490));
    }

    [Test]
    public void ResultDocument_WithoutHref_TakesItsSerializationParametersForThePrincipalResult()
    {
        // Act
        string result = Run(
            "<xsl:template match='/'><xsl:result-document doctype-system='out.dtd' cdata-section-elements='c'><out><c>a &amp; b</c></out></xsl:result-document></xsl:template>");

        // Assert
        Assert.That(result, Does.Contain("<!DOCTYPE out SYSTEM \"out.dtd\">"));
        Assert.That(result, Does.Contain("<c><![CDATA[a & b]]></c>"));
    }

    [TestCase("xs:float(-0.0E0)", "-0", TestName = "NegativeZeroFloat")]
    [TestCase("xs:double(-0.0E0)", "-0", TestName = "NegativeZeroDouble")]
    [TestCase("xs:double(0)", "0", TestName = "PositiveZero")]
    public void Message_NegativeZero_HasTheStringValueOfFandO17(string expression, string expected)
    {
        // Arrange
        List<XsltMessage> messages = new List<XsltMessage>();

        // Act
        Run("<xsl:template match='/'><xsl:message select='" + expression + "'/></xsl:template>", configure: t => t.MessageListener = messages.Add);

        // Assert
        Assert.That(messages[0].Text, Is.EqualTo(expected));
    }

    [Test]
    public void ResultDocument_WithoutHref_IsThePrincipalResult()
    {
        // Act
        string result = Run("<xsl:template match='/'><xsl:result-document><a>principal</a></xsl:result-document></xsl:template>");

        // Assert
        Assert.That(result, Is.EqualTo("<a>principal</a>"));
    }

    [TestCase("<xsl:variable name='v'><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:variable>", TestName = "InAVariable")]
    [TestCase("<b><xsl:attribute name='x'><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:attribute></b>", TestName = "InAnAttribute")]
    [TestCase("<xsl:message><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:message>", TestName = "InAMessage")]
    [TestCase("<xsl:value-of><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:value-of>", TestName = "InAValueOf")]
    public void ResultDocument_InTemporaryOutputState_RaisesXTDE1480(string body)
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'>" + body + "</xsl:template>",
            configure: t =>
            {
                t.BaseOutputUri = new Uri("file:///c:/out/main.xml");
                t.ResultDocumentHandler = new MemoryHandler();
                t.MessageListener = _ => { };
            }));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTDE1480));
    }

    [Test]
    public void ResultDocument_InAFunction_RaisesXTDE1480()
    {
        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:function name='my:f'><xsl:result-document href='a.xml'><a/></xsl:result-document></xsl:function>" +
            "<xsl:template match='/'><xsl:value-of select='my:f()'/></xsl:template>",
            configure: t =>
            {
                t.BaseOutputUri = new Uri("file:///c:/out/main.xml");
                t.ResultDocumentHandler = new MemoryHandler();
            }));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTDE1480));
    }

    [Test]
    public void ResultDocument_WithoutAHandler_IsDiscardedWithAWarning()
    {
        // Arrange
        XsltExecutable exe = Compile("<xsl:template match='/'><xsl:result-document href='a.xml'><a/></xsl:result-document>x</xsl:template>");
        XsltTransformer transformer = exe.CreateTransformer();
        transformer.BaseOutputUri = new Uri("file:///c:/out/main.xml");

        // Act
        string result = Transform(transformer, "<d/>");

        // Assert
        Assert.That(result, Is.EqualTo("x"));
        Assert.That(transformer.Warnings, Has.Count.EqualTo(1));
        Assert.That(transformer.Warnings[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        Assert.That(transformer.Warnings[0].Message, Does.Contain("file:///c:/out/a.xml"));
    }

    // ── Warnings ────────────────────────────────────────────────────────────

    [Test]
    public void Warnings_RunDiagnosticsOfTheLastRun_AreExposedAndReplacedByTheNextRun()
    {
        // Arrange
        XsltExecutable exe = Compile(
            "<xsl:template match='/'><out><xsl:copy-of select='/d/@a'/></out></xsl:template>");
        XsltTransformer transformer = exe.CreateTransformer();

        // Act
        string first = Transform(transformer, "<d a='1'/>");
        IReadOnlyList<Diagnostic> afterFirst = transformer.Warnings;
        string second = Transform(transformer, "<d/>");

        // Assert
        Assert.That(first, Is.EqualTo("<out a=\"1\"/>").Or.EqualTo("<out a=\"1\" />"));
        Assert.That(second, Is.EqualTo("<out/>").Or.EqualTo("<out />"));
        Assert.That(afterFirst, Is.Not.Null);
        Assert.That(transformer.Warnings, Is.Empty);
    }

    private static XsltExecutable Compile(string body)
    {
        string xsl = "<xsl:stylesheet version='2.0' xmlns:xsl='" + Xsl + "' xmlns:my='http://example.com/my' xmlns:xs='http://www.w3.org/2001/XMLSchema' exclude-result-prefixes='my xs'><xsl:output omit-xml-declaration='yes'/>" + body + "</xsl:stylesheet>";
        return new XsltCompiler().Compile(new StringReader(xsl));
    }

    private static string Transform(XsltTransformer transformer, string input)
    {
        using MemoryStream inputStream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        using MemoryStream output = new MemoryStream();
        transformer.Transform(inputStream, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static string Run(string body, string input = "<d/>", Action<XsltTransformer>? configure = null)
    {
        XsltTransformer transformer = Compile(body).CreateTransformer();
        configure?.Invoke(transformer);
        return Transform(transformer, input);
    }
}
