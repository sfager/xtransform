using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>The trace listener: template and function calls reported as they start and end.</summary>
[TestFixture]
public sealed class XsltTraceListenerTests
{
    private sealed class Recorder : IXsltTraceListener
    {
        public List<string> Events { get; } = new List<string>();

        public List<XsltTraceFrame> Entered_ { get; } = new List<XsltTraceFrame>();

        public void Entered(XsltTraceFrame frame)
        {
            Entered_.Add(frame);
            Events.Add("+" + Describe(frame));
        }

        public void Left(XsltTraceFrame frame) => Events.Add("-" + Describe(frame));

        private static string Describe(XsltTraceFrame frame) =>
            (frame.Kind == XsltTraceFrameKind.Function ? "f:" : "t:") + (frame.Name?.LocalName ?? frame.Match) + "@" + frame.Depth;
    }

    [Test]
    public void TraceListener_ApplyAndCallTemplate_ReportsNestedEnterAndLeavePairs()
    {
        // Arrange
        Recorder recorder = new Recorder();

        // Act
        Run(
            "<xsl:template match='/'><xsl:apply-templates select='d/e'/></xsl:template>" +
            "<xsl:template match='e'><xsl:call-template name='inner'/></xsl:template>" +
            "<xsl:template name='inner'/>",
            "<d><e/><e/></d>",
            recorder);

        // Assert
        Assert.That(recorder.Events, Is.EqualTo(L(
            "+t:/@1", "+t:e@2", "+t:inner@3", "-t:inner@3", "-t:e@2", "+t:e@2", "+t:inner@3", "-t:inner@3", "-t:e@2", "-t:/@1")));
    }

    [Test]
    public void TraceListener_Frame_CarriesNameMatchAndLocations()
    {
        // Arrange
        Recorder recorder = new Recorder();

        // Act
        Run("<xsl:template match='/'><xsl:call-template name='n'/></xsl:template><xsl:template name='n'/>", "<d/>", recorder);

        // Assert
        XsltTraceFrame root = recorder.Entered_[0];
        XsltTraceFrame named = recorder.Entered_[1];
        Assert.That(root.Match, Is.EqualTo("/"));
        Assert.That(root.Name, Is.Null);
        Assert.That(root.Kind, Is.EqualTo(XsltTraceFrameKind.Template));
        Assert.That(named.Name!.Value.LocalName, Is.EqualTo("n"));
        Assert.That(named.Location.Line, Is.GreaterThan(0));
        Assert.That(named.CallSite.Line, Is.GreaterThan(0));
    }

    [Test]
    public void TraceListener_StylesheetFunction_IsReportedAsAFunction()
    {
        // Arrange
        Recorder recorder = new Recorder();

        // Act
        Run(
            "<xsl:template match='/'><xsl:value-of select='my:f()'/></xsl:template><xsl:function name='my:f'><xsl:sequence select='1'/></xsl:function>",
            "<d/>",
            recorder);

        // Assert
        Assert.That(recorder.Events, Is.EqualTo(L("+t:/@1", "+f:f@1", "-f:f@1", "-t:/@1")));
        Assert.That(recorder.Entered_[1].Name!.Value.NamespaceUri, Is.EqualTo("http://example.com/my"));
    }

    [Test]
    public void TraceListener_RunEndsWithAnError_StillReportsEveryLeave()
    {
        // Arrange
        Recorder recorder = new Recorder();

        // Act
        XTransformException? ex = Assert.Throws<XsltDynamicException>(() => Run(
            "<xsl:template match='/'><xsl:call-template name='n'/></xsl:template><xsl:template name='n'><xsl:message terminate='yes'/></xsl:template>",
            "<d/>",
            recorder));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XsltErrors.XTMM9000));
        Assert.That(recorder.Events, Is.EqualTo(L("+t:/@1", "+t:n@2", "-t:n@2", "-t:/@1")));
    }

    [Test]
    public void TraceListener_NotSet_ResultIsTheSame()
    {
        // Arrange
        const string body = "<xsl:template match='/'><out><xsl:apply-templates/></out></xsl:template>";

        // Act
        string without = Run(body, "<d/>", null);
        string with = Run(body, "<d/>", new Recorder());

        // Assert
        Assert.That(with, Is.EqualTo(without));
    }

    private static string[] L(params string[] events) => events;

    private static string Run(string body, string input, IXsltTraceListener? listener)
    {
        string xsl = "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:my='http://example.com/my' exclude-result-prefixes='my'><xsl:output omit-xml-declaration='yes'/>" + body + "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(xsl)).CreateTransformer();
        transformer.TraceListener = listener;
        using MemoryStream inputStream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        using MemoryStream output = new MemoryStream();
        transformer.Transform(inputStream, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }
}
