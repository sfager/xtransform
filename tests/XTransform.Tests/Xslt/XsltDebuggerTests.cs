using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xslt;

/// <summary>The debugger hook: asked before each instruction of a stylesheet compiled for debugging.</summary>
[TestFixture]
public sealed class XsltDebuggerTests
{
    private sealed class Recorder : IXsltDebugger
    {
        public List<int> Lines { get; } = new List<int>();

        public List<(int Line, int Depth, string[] Stack, string[] Variables, string? Context, int Position)> Snapshots { get; } =
            new List<(int, int, string[], string[], string?, int)>();

        public int StopAtStep { get; set; } = int.MaxValue;

        public XsltDebugAction BeforeInstruction(XsltDebugState state)
        {
            Lines.Add(state.Location.Line);
            Snapshots.Add((
                state.Location.Line,
                state.Depth,
                state.CallStack.Select(f => f.Name?.LocalName ?? f.Match ?? "?").ToArray(),
                state.Variables.Select(v => (v.IsGlobal ? "g:" : "l:") + v.Name.LocalName + "=" + string.Join(",", v.Value.Select(i => i.GetStringValue()))).ToArray(),
                state.ContextItem?.GetStringValue(),
                state.ContextPosition));
            return Lines.Count >= StopAtStep ? XsltDebugAction.Stop : XsltDebugAction.Continue;
        }
    }

    private static readonly (string?, int)[] s_loopContexts = { ("a", 1), ("b", 2) };

    private static readonly string[] s_innerStack = { "/", "inner" };

    private const string Head = "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:my='urn:my'>\n<xsl:output omit-xml-declaration='yes'/>\n";

    private static XsltTransformer Make(string body, bool debugging)
    {
        XsltCompiler compiler = new XsltCompiler(new XsltCompilerOptions { EnableDebugging = debugging });
        return compiler.Compile(new StringReader(Head + body + "</xsl:stylesheet>")).CreateTransformer();
    }

    private static string Transform(XsltTransformer transformer, string input = "<d/>")
    {
        using MemoryStream inputStream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        using MemoryStream output = new MemoryStream();
        transformer.Transform(inputStream, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    [Test]
    public void Debugger_TemplateBody_IsAskedBeforeEachInstructionInOrder()
    {
        // Arrange
        Recorder recorder = new Recorder();
        XsltTransformer transformer = Make("<xsl:template match='/'>\n<xsl:variable name='v' select='1'/>\n<xsl:value-of select='$v'/>\n</xsl:template>", debugging: true);
        transformer.Debugger = recorder;

        // Act
        string result = Transform(transformer);

        // Assert
        Assert.That(result, Is.EqualTo("1"));
        Assert.That(recorder.Lines, Is.EqualTo(new List<int> { 4, 5 }));
    }

    [Test]
    public void Debugger_TemplateWithASingleInstruction_IsStillAskedAboutIt()
    {
        // Arrange
        Recorder recorder = new Recorder();
        XsltTransformer transformer = Make("<xsl:template match='/'><xsl:value-of select='1'/></xsl:template>", debugging: true);
        transformer.Debugger = recorder;

        // Act
        Transform(transformer);

        // Assert
        Assert.That(recorder.Lines, Is.EqualTo(new List<int> { 3 }));
    }

    [Test]
    public void Debugger_NestedTemplateCalls_ShowDepthAndCallStack()
    {
        // Arrange
        Recorder recorder = new Recorder();
        XsltTransformer transformer = Make(
            "<xsl:template match='/'><xsl:call-template name='inner'/></xsl:template>\n<xsl:template name='inner'><xsl:value-of select='2'/></xsl:template>",
            debugging: true);
        transformer.Debugger = recorder;

        // Act
        Transform(transformer);

        // Assert
        var inner = recorder.Snapshots.Last();
        Assert.That(inner.Depth, Is.EqualTo(2));
        Assert.That(inner.Stack, Is.EqualTo(s_innerStack));
        Assert.That(recorder.Snapshots[0].Depth, Is.EqualTo(1));
    }

    [Test]
    public void Debugger_Variables_ShowLocalsParametersAndGlobalsWithShadowing()
    {
        // Arrange
        Recorder recorder = new Recorder();
        XsltTransformer transformer = Make(
            "<xsl:variable name='g' select=\"'G'\"/>\n" +
            "<xsl:template match='/'><xsl:call-template name='t'><xsl:with-param name='p' select='5'/></xsl:call-template></xsl:template>\n" +
            "<xsl:template name='t'><xsl:param name='p'/><xsl:variable name='x' select='1'/><xsl:variable name='x' select='2'/><xsl:value-of select='$x'/></xsl:template>",
            debugging: true);
        transformer.Debugger = recorder;

        // Act
        Transform(transformer);

        // Assert: at the last step the innermost x wins and the shadowed one is left out
        string[] variables = recorder.Snapshots.Last().Variables;
        Assert.That(variables, Does.Contain("l:x=2"));
        Assert.That(variables, Does.Not.Contain("l:x=1"));
        Assert.That(variables, Does.Contain("l:p=5"));
        Assert.That(variables, Does.Contain("g:g=G"));
    }

    [Test]
    public void Debugger_ForEach_ReportsContextItemAndPosition()
    {
        // Arrange
        Recorder recorder = new Recorder();
        XsltTransformer transformer = Make("<xsl:template match='/'><xsl:for-each select='d/i'><xsl:value-of select='.'/></xsl:for-each></xsl:template>", debugging: true);
        transformer.Debugger = recorder;

        // Act
        string result = Transform(transformer, "<d><i>a</i><i>b</i></d>");

        // Assert
        Assert.That(result, Is.EqualTo("ab"));
        var inLoop = recorder.Snapshots.Where(s => s.Context is "a" or "b").ToArray();
        Assert.That(inLoop.Select(s => (s.Context, s.Position)), Is.EqualTo(s_loopContexts));
    }

    [Test]
    public void Debugger_Stop_EndsTheRunWithOperationCanceled()
    {
        // Arrange
        Recorder recorder = new Recorder { StopAtStep = 2 };
        XsltTransformer transformer = Make("<xsl:template match='/'>\n<xsl:value-of select='1'/>\n<xsl:value-of select='2'/>\n<xsl:value-of select='3'/>\n</xsl:template>", debugging: true);
        transformer.Debugger = recorder;

        // Act
        Assert.Throws<OperationCanceledException>(() => Transform(transformer));

        // Assert
        Assert.That(recorder.Lines, Has.Count.EqualTo(2));
    }

    [Test]
    public void Debugger_SetOnAStylesheetNotCompiledForDebugging_IsRefused()
    {
        // Arrange
        XsltTransformer transformer = Make("<xsl:template match='/'/>", debugging: false);
        transformer.Debugger = new Recorder();

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => Transform(transformer));
    }

    [Test]
    public void EnableDebugging_NoDebuggerSet_ResultIsTheSame()
    {
        // Arrange
        const string body = "<xsl:template match='/'><out><xsl:for-each select='d/i'><xsl:if test='. != 2'><xsl:copy-of select='.'/></xsl:if></xsl:for-each>text</out></xsl:template>";
        const string input = "<d><i>1</i><i>2</i><i>3</i></d>";

        // Act
        string plain = Transform(Make(body, debugging: false), input);
        string debuggable = Transform(Make(body, debugging: true), input);

        // Assert
        Assert.That(debuggable, Is.EqualTo(plain));
    }

    [Test]
    public void Debugger_StylesheetFunction_IsSteppedThroughAndSeesItsParameter()
    {
        // Arrange
        Recorder recorder = new Recorder();
        XsltTransformer transformer = Make(
            "<xsl:template match='/'><xsl:value-of select='my:f(7)'/></xsl:template>\n<xsl:function name='my:f'><xsl:param name='n'/><xsl:sequence select='$n'/></xsl:function>",
            debugging: true);
        transformer.Debugger = recorder;

        // Act
        string result = Transform(transformer);

        // Assert
        Assert.That(result, Is.EqualTo("7"));
        Assert.That(recorder.Snapshots.Last().Variables, Does.Contain("l:n=7"));
    }
}
