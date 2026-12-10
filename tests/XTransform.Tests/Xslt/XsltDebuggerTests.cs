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
    private static readonly string[] s_scopeResults = { "17", "text", "1", "1" };
    private static readonly string[] s_forty2 = { "42" };
    private static readonly string[] s_errorCodes = { "XPST0008", "XPST0003", "FOAR0001", "XPST0017" };
    private static readonly string[] s_unknownVariable = { "XPST0008" };
    private static readonly string[] s_one = { "1" };
    private static readonly string[] s_bigCounts = { "5000", "5000" };
    private static readonly int[] s_cut = { 1000 };
    private static readonly string[] s_twoTwice = { "2", "2" };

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

    // ── Evaluating an expression at a step ────────────────────────────────────

    // Runs the stylesheet and, at the first step on the given line, evaluates each expression; returns what each gave (a value or an error code).
    private static (List<string> Results, int Steps, int StepsAfter) EvaluateAt(string body, int line, params string[] expressions)
    {
        List<string> results = new List<string>();
        int steps = 0;
        int stepsBefore = 0;
        int stepsAfter = 0;
        bool done = false;
        XsltTransformer transformer = Make(body, debugging: true);
        transformer.Debugger = new Probe(state =>
        {
            steps++;
            if (!done && state.Location.Line == line)
            {
                done = true;
                stepsBefore = steps;
                foreach (string expression in expressions)
                {
                    try
                    {
                        results.Add(string.Join(",", state.Evaluate(expression).Select(i => i.GetStringValue())));
                    }
                    catch (XTransformException ex)
                    {
                        results.Add(ex.ErrorCode.LocalName);
                    }
                }

                stepsAfter = steps;
            }
        });
        Transform(transformer, "<d>text</d>");
        return (results, stepsBefore, stepsAfter);
    }

    private sealed class Probe : IXsltDebugger
    {
        private readonly Action<XsltDebugState> _onStep;

        public Probe(Action<XsltDebugState> onStep) => _onStep = onStep;

        public XsltDebugAction BeforeInstruction(XsltDebugState state)
        {
            _onStep(state);
            return XsltDebugAction.Continue;
        }
    }

    [Test]
    public void Evaluate_AtAStep_SeesVariablesParametersGlobalsAndTheContext()
    {
        // Arrange: line 3 global, 4 template, 5 param, 6 variable, 7 the instruction we stop at
        string body =
            "<xsl:variable name='g' select='10'/>\n" +
            "<xsl:template match='/' name='t'>\n" +
            "<xsl:param name='p' select='2'/>\n" +
            "<xsl:variable name='x' select='5'/>\n" +
            "<xsl:value-of select='$x'/>\n" +
            "</xsl:template>\n";

        // Act
        var (results, _, _) = EvaluateAt(body, 7, "$x + $p + $g", "string(.)", "position()", "count(d)");

        // Assert
        Assert.That(results, Is.EqualTo(s_scopeResults));
    }

    [Test]
    public void Evaluate_UsesTheInstructionsNamespacesAndTheStylesheetsFunctions()
    {
        // Arrange
        string body =
            "<xsl:function name='my:twice'><xsl:param name='n'/><xsl:sequence select='$n * 2'/></xsl:function>\n" +
            "<xsl:template match='/'>\n" +
            "<xsl:value-of select='1'/>\n" +
            "</xsl:template>\n";

        // Act
        var (results, _, _) = EvaluateAt(body, 5, "my:twice(21)");

        // Assert
        Assert.That(results, Is.EqualTo(s_forty2));
    }

    [Test]
    public void Evaluate_CallingAStylesheetFunction_DoesNotAskTheDebuggerAboutTheFunctionsInstructions()
    {
        // Arrange
        string body =
            "<xsl:function name='my:twice'><xsl:param name='n'/><xsl:variable name='m' select='$n'/><xsl:sequence select='$m * 2'/></xsl:function>\n" +
            "<xsl:template match='/'>\n" +
            "<xsl:value-of select='1'/>\n" +
            "</xsl:template>\n";

        // Act
        var (_, steps, stepsAfter) = EvaluateAt(body, 5, "my:twice(1)", "my:twice(2)");

        // Assert
        Assert.That(steps, Is.EqualTo(stepsAfter), "the debugger was not asked about anything while the expressions ran");
    }

    [Test]
    public void Evaluate_Errors_ReportTheExactCodes()
    {
        // Arrange
        string body = "<xsl:template match='/'>\n<xsl:value-of select='1'/>\n</xsl:template>\n";

        // Act
        var (results, _, _) = EvaluateAt(body, 4, "$nope", "1 +", "1 div 0", "nofunction()");

        // Assert
        Assert.That(results, Is.EqualTo(s_errorCodes));
    }

    [Test]
    public void Evaluate_AVariableDeclaredByTheInstructionItself_IsNotInScopeBeforeItRuns()
    {
        // Arrange
        string body = "<xsl:template match='/'>\n<xsl:variable name='v' select='1'/>\n<xsl:value-of select='$v'/>\n</xsl:template>\n";

        // Act
        var (beforeDeclaration, _, _) = EvaluateAt(body, 4, "$v");
        var (afterDeclaration, _, _) = EvaluateAt(body, 5, "$v");

        // Assert
        Assert.That(beforeDeclaration, Is.EqualTo(s_unknownVariable));
        Assert.That(afterDeclaration, Is.EqualTo(s_one));
    }

    [Test]
    public void Evaluate_ManyItems_IsCutAtOneThousand()
    {
        // Arrange
        string body = "<xsl:template match='/'>\n<xsl:value-of select='1'/>\n</xsl:template>\n";

        // Act
        var (results, _, _) = EvaluateAt(body, 4, "count(1 to 5000)", "(1 to 5000)[last()]");
        List<int> counts = new List<int>();
        XsltTransformer transformer = Make(body, debugging: true);
        transformer.Debugger = new Probe(state =>
        {
            if (state.Location.Line == 4)
            {
                counts.Add(state.Evaluate("1 to 5000").Count);
            }
        });
        Transform(transformer);

        // Assert
        Assert.That(results, Is.EqualTo(s_bigCounts));
        Assert.That(counts, Is.EqualTo(s_cut));
    }

    [TestCase("()", false)]
    [TestCase("'a'", true)]
    [TestCase("''", false)]
    [TestCase("0", false)]
    [TestCase("2", true)]
    [TestCase("d", true)]
    [TestCase("d/nothing", false)]
    [TestCase("1 = 2", false)]
    public void EvaluateBoolean_Expression_GivesTheEffectiveBooleanValue(string expression, bool expected)
    {
        // Arrange
        bool? actual = null;
        XsltTransformer transformer = Make("<xsl:template match='/'>\n<xsl:value-of select='1'/>\n</xsl:template>\n", debugging: true);
        transformer.Debugger = new Probe(state =>
        {
            if (state.Location.Line == 4)
            {
                actual = state.EvaluateBoolean(expression);
            }
        });

        // Act
        Transform(transformer, "<d>text</d>");

        // Assert
        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void EvaluateBoolean_NoEffectiveBooleanValue_RaisesFORG0006()
    {
        // Arrange
        XTransformException? caught = null;
        XsltTransformer transformer = Make("<xsl:template match='/'>\n<xsl:value-of select='1'/>\n</xsl:template>\n", debugging: true);
        transformer.Debugger = new Probe(state =>
        {
            if (state.Location.Line == 4)
            {
                caught = Assert.Catch<XTransformException>(() => state.EvaluateBoolean("(1, 2)"));
            }
        });

        // Act
        Transform(transformer);

        // Assert
        Assert.That(caught!.ErrorCode, Is.EqualTo(XPathErrors.FORG0006));
    }

    [Test]
    public void Evaluate_SameExpressionTwice_GivesTheSameValue()
    {
        // Arrange
        string body = "<xsl:template match='/'>\n<xsl:value-of select='1'/>\n</xsl:template>\n";

        // Act
        var (results, _, _) = EvaluateAt(body, 4, "1 + 1", "1 + 1");

        // Assert
        Assert.That(results, Is.EqualTo(s_twoTwice));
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
