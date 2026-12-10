using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

// These run the real engine under a real session: the pausing is a conversation between the run thread and the test.
[TestFixture]
internal sealed class DebugSessionTests
{
    // Lines: 4 variable, 5 call-template, 6 value-of (after the call), 9 value-of inside the called template.
    internal const string Stylesheet =
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">\n" +
        "<xsl:output method=\"text\"/>\n" +
        "<xsl:template match=\"/\">\n" +
        "<xsl:variable name=\"v\" select=\"1\"/>\n" +
        "<xsl:call-template name=\"inner\"/>\n" +
        "<xsl:value-of select=\"'done'\"/>\n" +
        "</xsl:template>\n" +
        "<xsl:template name=\"inner\">\n" +
        "<xsl:value-of select=\"'in'\"/>\n" +
        "</xsl:template>\n" +
        "</xsl:stylesheet>";

    private readonly List<DebugSnapshot> _pauses = new List<DebugSnapshot>();
    private SemaphoreSlim _paused = null!;

    private static int[] L(params int[] lines) => lines;

    private static readonly string[] s_frameNames = { "match=\"/\"", "inner" };
    private static readonly DebugVariable[] s_variables = { new DebugVariable("v", "1", false) };

    [SetUp]
    public void SetUp() => _paused = new SemaphoreSlim(0);

    [TearDown]
    public void TearDown() => _paused.Dispose();

    private DebugSession Create(bool pauseAtStart)
    {
        DebugSession session = new DebugSession(null, pauseAtStart, action => action());
        session.Paused += snapshot =>
        {
            lock (_pauses)
            {
                _pauses.Add(snapshot);
            }

            _paused.Release();
        };
        return session;
    }

    private static Task<TransformResult> Start(DebugSession session) =>
        new TransformService().RunAsync(new TransformRequest("<d>text</d>", null, Stylesheet, null, Debugger: session), CancellationToken.None);

    private DebugSnapshot NextPause()
    {
        Assert.That(_paused.Wait(TimeSpan.FromSeconds(20)), Is.True, "the run did not pause");
        lock (_pauses)
        {
            return _pauses[_pauses.Count - 1];
        }
    }

    [Test]
    public void Breakpoint_OnALine_PausesThereAndContinueFinishesTheRun()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(6));

        // Act
        Task<TransformResult> run = Start(session);
        DebugSnapshot pause = NextPause();
        session.Resume(DebugStepKind.Continue);
        TransformResult result = run.GetAwaiter().GetResult();

        // Assert
        Assert.That(pause.Line, Is.EqualTo(6));
        Assert.That(pause.ModuleUri, Is.Null);
        Assert.That(result.Success, Is.True);
        Assert.That(result.Output, Is.EqualTo("indone"));
    }

    [Test]
    public void PauseAtStart_PausesBeforeTheFirstInstruction()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: true);

        // Act
        Task<TransformResult> run = Start(session);
        DebugSnapshot pause = NextPause();
        session.Stop();
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(pause.Line, Is.EqualTo(4));
        Assert.That(pause.Depth, Is.EqualTo(1));
    }

    [Test]
    public void StepInto_AtACall_PausesInsideTheCalledTemplate()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(5));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        session.Resume(DebugStepKind.StepInto);
        DebugSnapshot inside = NextPause();
        session.Resume(DebugStepKind.Continue);
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(inside.Line, Is.EqualTo(9));
        Assert.That(inside.Depth, Is.EqualTo(2));
        Assert.That(inside.Frames.Select(f => f.Name), Is.EqualTo(s_frameNames));
        Assert.That(inside.Frames[0].Line, Is.EqualTo(5), "the outer template has reached its call");
        Assert.That(inside.Frames[1].Line, Is.EqualTo(9));
    }

    [Test]
    public void StepOver_AtACall_RunsTheCalledTemplateAndPausesAtTheNextInstruction()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(5));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        session.Resume(DebugStepKind.StepOver);
        DebugSnapshot after = NextPause();
        session.Resume(DebugStepKind.Continue);
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(after.Line, Is.EqualTo(6));
        Assert.That(after.Depth, Is.EqualTo(1));
    }

    [Test]
    public void StepOut_InsideACalledTemplate_PausesBackInTheCaller()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(9));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        session.Resume(DebugStepKind.StepOut);
        DebugSnapshot back = NextPause();
        session.Resume(DebugStepKind.Continue);
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(back.Line, Is.EqualTo(6));
        Assert.That(back.Depth, Is.EqualTo(1));
    }

    [Test]
    public void Pause_Snapshot_ShowsVariablesAndTheContextItem()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(5));

        // Act
        Task<TransformResult> run = Start(session);
        DebugSnapshot pause = NextPause();
        session.Stop();
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(pause.Variables, Is.EqualTo(s_variables));
        Assert.That(pause.Context, Is.EqualTo("document-node() (1 of 1)"));
    }

    [Test]
    public void Stop_WhilePaused_EndsTheRunAsCancelled()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(4));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        session.Stop();
        TransformResult result = run.GetAwaiter().GetResult();

        // Assert
        Assert.That(result.Cancelled, Is.True);
        Assert.That(result.Success, Is.False);
    }

    [Test]
    public void Breakpoint_InAnotherModuleKey_DoesNotPause()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(@"C:\elsewhere\lib.xsl", L(6));

        // Act
        TransformResult result = Start(session).GetAwaiter().GetResult();

        // Assert
        Assert.That(result.Output, Is.EqualTo("indone"));
        Assert.That(_pauses, Is.Empty);
    }

    [Test]
    public void SetBreakpoints_ReplacesTheModulesLines()
    {
        // Arrange
        using DebugSession session = Create(pauseAtStart: false);
        session.SetBreakpoints(string.Empty, L(5));
        session.SetBreakpoints(string.Empty, L(6));

        // Act
        Task<TransformResult> run = Start(session);
        DebugSnapshot pause = NextPause();
        session.Stop();
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(pause.Line, Is.EqualTo(6));
    }

    [TestCase("", "()")]
    public void Render_EmptySequence_IsParentheses(string unused, string expected)
    {
        // Arrange / Act
        string text = DebugSession.Render(XTransform.Xdm.XdmSequence.Empty);

        // Assert
        Assert.That(text, Is.EqualTo(expected));
        Assert.That(unused, Is.Empty);
    }

    [Test]
    public void Render_ManyItems_ShowsTheCountAndTheFirstFew()
    {
        // Arrange
        XTransform.Xdm.XdmSequence sequence = XTransform.Xdm.XdmSequence.Of(
            Enumerable.Range(1, 9).Select(i => (XTransform.Xdm.XdmItem)XTransform.Xdm.XdmAtomicValue.Integer(i)).ToArray());

        // Act
        string text = DebugSession.Render(sequence);

        // Assert
        Assert.That(text, Is.EqualTo("(9) 1, 2, 3, 4, 5, ..."));
    }
}
