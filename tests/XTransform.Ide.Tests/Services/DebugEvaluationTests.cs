using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

// Conditional breakpoints and evaluation at a pause, on the real engine under a real session.
[TestFixture]
internal sealed class DebugEvaluationTests
{
    // Lines: 3 function body, 5 for-each, 6 value-of inside the loop (runs for 1, 2, 3).
    internal const string Stylesheet =
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\">\n" +
        "<xsl:output method=\"text\"/>\n" +
        "<xsl:function name=\"f:twice\"><xsl:param name=\"n\"/><xsl:sequence select=\"$n * 2\"/></xsl:function>\n" +
        "<xsl:template match=\"/\">\n" +
        "<xsl:for-each select=\"1 to 3\">\n" +
        "<xsl:value-of select=\".\"/>\n" +
        "</xsl:for-each>\n" +
        "</xsl:template>\n" +
        "</xsl:stylesheet>";

    private static readonly string[] s_onlyTwo = { "6:2 (2 of 3)" };

    private readonly List<DebugSnapshot> _pauses = new List<DebugSnapshot>();
    private SemaphoreSlim _paused = null!;

    [SetUp]
    public void SetUp()
    {
        _paused = new SemaphoreSlim(0);
        _pauses.Clear();
    }

    [TearDown]
    public void TearDown() => _paused.Dispose();

    private DebugSession Create()
    {
        DebugSession session = new DebugSession(null, false, action => action());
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
        new TransformService().RunAsync(new TransformRequest("<d/>", null, Stylesheet, null, Debugger: session), CancellationToken.None);

    private DebugSnapshot NextPause()
    {
        Assert.That(_paused.Wait(TimeSpan.FromSeconds(20)), Is.True, "the run did not pause");
        lock (_pauses)
        {
            return _pauses[_pauses.Count - 1];
        }
    }

    private static Dictionary<int, string?> At(int line, string? condition) => new Dictionary<int, string?> { [line] = condition };

    [Test]
    public void Breakpoint_ConditionTrueOnlyOnce_PausesOnlyThen()
    {
        // Arrange
        using DebugSession session = Create();
        session.SetBreakpoints(string.Empty, At(6, ". = 2"));

        // Act
        Task<TransformResult> run = Start(session);
        DebugSnapshot pause = NextPause();
        session.Resume(DebugStepKind.Continue);
        TransformResult result = run.GetAwaiter().GetResult();

        // Assert
        Assert.That(pause.Line, Is.EqualTo(6));
        Assert.That(pause.Context, Does.Contain("2"));
        Assert.That(pause.Note, Is.Null);
        Assert.That(_pauses.Select(p => p.Line + ":" + p.Context), Is.EqualTo(s_onlyTwo));
        Assert.That(result.Output, Is.EqualTo("123"));
    }

    [Test]
    public void Breakpoint_ConditionAlwaysFalse_NeverPauses()
    {
        // Arrange
        using DebugSession session = Create();
        session.SetBreakpoints(string.Empty, At(6, ". = 99"));

        // Act
        TransformResult result = Start(session).GetAwaiter().GetResult();

        // Assert
        Assert.That(_pauses, Is.Empty);
        Assert.That(result.Output, Is.EqualTo("123"));
    }

    [Test]
    public void Breakpoint_ConditionThatFails_PausesAndSaysWhy()
    {
        // Arrange
        using DebugSession session = Create();
        session.SetBreakpoints(string.Empty, At(6, "$nope"));

        // Act
        Task<TransformResult> run = Start(session);
        DebugSnapshot pause = NextPause();
        session.Stop();
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(pause.Line, Is.EqualTo(6));
        Assert.That(pause.Note, Does.Contain("XPST0008"));
    }

    [Test]
    public void EvaluateAsync_AtAPause_GivesValuesAndErrors()
    {
        // Arrange
        using DebugSession session = Create();
        session.SetBreakpoints(string.Empty, At(6, null));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        DebugEvaluation context = session.EvaluateAsync("string(.)").GetAwaiter().GetResult();
        DebugEvaluation function = session.EvaluateAsync("f:twice(21)").GetAwaiter().GetResult();
        DebugEvaluation error = session.EvaluateAsync("$nope").GetAwaiter().GetResult();
        session.Stop();
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(context.Succeeded, Is.True);
        Assert.That(context.Text, Does.Contain("1"));
        Assert.That(function.Succeeded, Is.True);
        Assert.That(function.Text, Does.Contain("42"));
        Assert.That(error.Succeeded, Is.False);
        Assert.That(error.Text, Does.StartWith("XPST0008"));
    }

    [Test]
    public void EvaluateAsync_WhenNotPaused_SaysSo()
    {
        // Arrange
        using DebugSession session = Create();

        // Act
        DebugEvaluation before = session.EvaluateAsync("1").GetAwaiter().GetResult();

        // Assert
        Assert.That(before.Succeeded, Is.False);
        Assert.That(before.Text, Is.EqualTo(DebugEvaluation.NotPaused.Text));
    }

    [Test]
    public void EvaluateAsync_AfterTheRunResumed_SaysNotPaused()
    {
        // Arrange
        using DebugSession session = Create();
        session.SetBreakpoints(string.Empty, At(6, ". = 3"));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        session.Resume(DebugStepKind.Continue);
        run.GetAwaiter().GetResult();
        DebugEvaluation after = session.EvaluateAsync("1").GetAwaiter().GetResult();

        // Assert
        Assert.That(after.Succeeded, Is.False);
    }

    [Test]
    public void EvaluateAsync_QueuedWhileTheRunIsStopped_StillCompletes()
    {
        // Arrange
        using DebugSession session = Create();
        session.SetBreakpoints(string.Empty, At(6, null));

        // Act
        Task<TransformResult> run = Start(session);
        NextPause();
        Task<DebugEvaluation> first = session.EvaluateAsync("1 + 1");
        session.Stop();
        Task<DebugEvaluation> second = session.EvaluateAsync("2 + 2");
        run.GetAwaiter().GetResult();

        // Assert
        Assert.That(Task.WaitAll(new Task[] { first, second }, TimeSpan.FromSeconds(20)), Is.True, "an evaluation was left waiting");
    }
}
