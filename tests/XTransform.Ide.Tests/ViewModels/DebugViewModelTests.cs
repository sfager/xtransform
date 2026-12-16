using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

// The real engine runs under the view model; the test waits for the run thread to reach each state.
[TestFixture]
internal sealed class DebugViewModelTests
{
    private static readonly string[] s_twoTemplates = { "match=\"/\"", "inner" };
    private static readonly string[] s_oneTemplate = { "match=\"/\"" };
    private static readonly string[] s_variable = { "v=1" };
    private static readonly int[] s_seven = { 7 };

    private MainViewModel _main = null!;
    private DebugViewModel _debug = null!;
    private XsltDocumentViewModel _stylesheet = null!;
    private DocumentViewModel _source = null!;

    [SetUp]
    public void SetUp()
    {
        _main = new MainViewModel(
            new FakeFileService(),
            new FakeFileDialogService(),
            new FakeMessageService(),
            new DocumentServices(new XmlChecker(), new FakeWorkScheduler()),
            new TransformService(),
            new FakeXPathService());
        _debug = _main.Debug;
        _main.NewXmlCommand.Execute(null);
        _source = _main.ActiveDocument!;
        _source.Text = "<d>text</d>";
        _main.NewXsltCommand.Execute(null);
        _stylesheet = (XsltDocumentViewModel)_main.ActiveDocument!;
        _stylesheet.Text = DebugSessionTests.Stylesheet;
    }

    private static void WaitFor(Func<bool> condition, string what)
    {
        Stopwatch timer = Stopwatch.StartNew();
        while (!condition())
        {
            if (timer.Elapsed > TimeSpan.FromSeconds(20))
            {
                Assert.Fail("Timed out waiting for " + what);
            }

            System.Threading.Thread.Sleep(5);
        }
    }

    private Task StartWithBreakpoint(int line)
    {
        _stylesheet.ToggleBreakpoint(line);
        Task run = _debug.StartOrContinueCommand.ExecuteAsync(null);
        WaitFor(() => _debug.State == DebugState.Paused, "the pause");
        return run;
    }

    [Test]
    public void Start_NothingChosen_CannotExecute()
    {
        // Arrange
        MainViewModel empty = new MainViewModel(
            new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), new FakeWorkScheduler()), new TransformService(), new FakeXPathService());

        // Act / Assert
        Assert.That(empty.Debug.StartOrContinueCommand.CanExecute(null), Is.False);
        Assert.That(empty.Debug.StepOverCommand.CanExecute(null), Is.False);
        Assert.That(empty.Debug.StopCommand.CanExecute(null), Is.False);
    }

    [Test]
    public async Task Start_AfterARunFinishes_TellsTheButtonsSoTheyEnableAgain()
    {
        // Arrange: a button shows what the command said the last time it raised CanExecuteChanged.
        bool? startShown = null;
        bool? intoShown = null;
        _debug.StartOrContinueCommand.CanExecuteChanged += (_, _) => startShown = _debug.StartOrContinueCommand.CanExecute(null);
        _debug.StepIntoCommand.CanExecuteChanged += (_, _) => intoShown = _debug.StepIntoCommand.CanExecute(null);

        // Act
        await _main.Transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_main.Transform.RunCommand.IsRunning, Is.False);
        Assert.That(startShown, Is.True);
        Assert.That(intoShown, Is.True);
    }

    [Test]
    public async Task Breakpoint_Hit_ShowsTheLineTheStackAndTheVariablesAndLocksTheDocuments()
    {
        // Arrange / Act
        Task run = StartWithBreakpoint(5);

        // Assert
        Assert.That(_stylesheet.CurrentDebugLine, Is.EqualTo(5));
        Assert.That(_debug.CallStack.Select(f => f.Name), Is.EqualTo(s_oneTemplate));
        Assert.That(_debug.Variables.Select(v => v.Name + "=" + v.Value), Is.EqualTo(s_variable));
        Assert.That(_debug.Status, Does.Contain("line 5"));
        Assert.That(_stylesheet.IsReadOnly && _source.IsReadOnly, Is.True);
        Assert.That(_debug.StepOverCommand.CanExecute(null), Is.True);
        Assert.That(_main.ActiveDocument, Is.SameAs(_stylesheet));

        _debug.StopCommand.Execute(null);
        await run;
    }

    [Test]
    public async Task Continue_WhilePaused_IsEnabledEvenThoughTheStartCommandIsStillRunning()
    {
        // Arrange
        Task run = StartWithBreakpoint(5);

        // Act / Assert
        Assert.That(_debug.StartOrContinueCommand.CanExecute(null), Is.True);
        Assert.That(_debug.StepIntoCommand.CanExecute(null), Is.True);

        _debug.StopCommand.Execute(null);
        await run;
    }

    [Test]
    public async Task Continue_FromAPause_FinishesShowsTheResultAndUnlocks()
    {
        // Arrange
        Task run = StartWithBreakpoint(5);

        // Act
        _debug.StartOrContinueCommand.Execute(null);
        await run;

        // Assert
        Assert.That(_debug.State, Is.EqualTo(DebugState.Idle));
        Assert.That(_main.Transform.Outputs.Single().Text, Is.EqualTo("indone"));
        Assert.That(_stylesheet.CurrentDebugLine, Is.Null);
        Assert.That(_stylesheet.IsReadOnly || _source.IsReadOnly, Is.False);
        Assert.That(_debug.CallStack, Is.Empty);
        Assert.That(_debug.Status, Does.Contain("finished"));
    }

    [Test]
    public async Task StepInto_FromIdle_PausesAtTheFirstInstructionThenStepsOnOneAtATime()
    {
        // Arrange
        Task run = _debug.StepIntoCommand.ExecuteAsync(null);
        WaitFor(() => _debug.State == DebugState.Paused, "the first pause");

        // Act
        int first = _stylesheet.CurrentDebugLine!.Value;
        _debug.StepIntoCommand.Execute(null);
        WaitFor(() => _debug.State == DebugState.Paused && _stylesheet.CurrentDebugLine != first, "the second pause");

        // Assert
        Assert.That(first, Is.EqualTo(4));
        Assert.That(_stylesheet.CurrentDebugLine, Is.EqualTo(5));

        _debug.StopCommand.Execute(null);
        await run;
    }

    [Test]
    public async Task StepInto_AtACall_ShowsTheTwoTemplatesOnTheStack()
    {
        // Arrange
        Task run = StartWithBreakpoint(5);

        // Act
        _debug.StepIntoCommand.Execute(null);
        WaitFor(() => _debug.State == DebugState.Paused && _debug.CallStack.Count == 2, "the pause inside the template");

        // Assert
        Assert.That(_stylesheet.CurrentDebugLine, Is.EqualTo(9));
        Assert.That(_debug.CallStack.Select(f => f.Name), Is.EqualTo(s_twoTemplates));

        _debug.StopCommand.Execute(null);
        await run;
    }

    [Test]
    public async Task Stop_WhilePaused_EndsTheSessionWithoutAResult()
    {
        // Arrange
        Task run = StartWithBreakpoint(5);

        // Act
        _debug.StopCommand.Execute(null);
        await run;

        // Assert
        Assert.That(_debug.State, Is.EqualTo(DebugState.Idle));
        Assert.That(_debug.Status, Does.Contain("stopped"));
        Assert.That(_main.Transform.Outputs, Is.Empty);
        Assert.That(_stylesheet.IsReadOnly, Is.False);
    }

    [Test]
    public async Task ToggleBreakpoint_WhilePaused_TakesEffectWhenTheRunContinues()
    {
        // Arrange
        Task run = StartWithBreakpoint(4);

        // Act
        _stylesheet.ToggleBreakpoint(6);
        _debug.StartOrContinueCommand.Execute(null);
        WaitFor(() => _debug.State == DebugState.Paused && _stylesheet.CurrentDebugLine == 6, "the pause at the new breakpoint");

        // Assert
        Assert.That(_stylesheet.CurrentDebugLine, Is.EqualTo(6));

        _debug.StopCommand.Execute(null);
        await run;
    }

    [Test]
    public async Task Run_StylesheetErrorAtRuntime_ShowsTheErrorAndEndsTheSession()
    {
        // Arrange
        _stylesheet.Text = "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template match=\"/\"><xsl:message terminate=\"yes\"/></xsl:template></xsl:stylesheet>";

        // Act
        await _debug.StartOrContinueCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_debug.State, Is.EqualTo(DebugState.Idle));
        Assert.That(_debug.Status, Does.Contain("error"));
        Assert.That(_main.Transform.Diagnostics.Any(d => d.Code == "XTMM9000"), Is.True);
    }

    [Test]
    public async Task GoToDebugFrame_Frame_ActivatesTheStylesheetAtThatLine()
    {
        // Arrange
        Task run = StartWithBreakpoint(5);
        _main.ActiveDocument = _source;

        // Act
        _main.GoToDebugFrameCommand.Execute(new DebugFrame("t", null, 6, 3));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(_stylesheet));
        Assert.That(_stylesheet.TryTakePendingNavigation(out int line, out _), Is.True);

        _debug.StopCommand.Execute(null);
        await run;
        Assert.That(line, Is.EqualTo(6));
    }

    [Test]
    public void ToggleBreakpoint_ActiveStylesheet_UsesTheCaretLine()
    {
        // Arrange
        _stylesheet.SetCaret(7, 1);

        // Act
        _main.ToggleBreakpointCommand.Execute(null);

        // Assert
        Assert.That(_stylesheet.BreakpointLines(), Is.EqualTo(s_seven));
    }

    [Test]
    public void ToggleBreakpoint_ActiveXmlDocument_DoesNothing()
    {
        // Arrange
        _main.ActiveDocument = _source;

        // Act
        _main.ToggleBreakpointCommand.Execute(null);

        // Assert
        Assert.That(_stylesheet.Breakpoints, Is.Empty);
    }
}

[TestFixture]
internal sealed class XsltDocumentBreakpointTests
{
    private static XsltDocumentViewModel Create() =>
        new XsltDocumentViewModel("a.xsl", null, "<x/>", new System.Text.UTF8Encoding(false), new DocumentServices(new XmlChecker(), new FakeWorkScheduler()));

    [Test]
    public void ToggleBreakpoint_TwiceOnALine_SetsThenClearsItAndRaisesTheEventEachTime()
    {
        // Arrange
        XsltDocumentViewModel document = Create();
        int raised = 0;
        document.BreakpointsChanged += (_, _) => raised++;

        // Act
        document.ToggleBreakpoint(3);
        bool afterFirst = document.Breakpoints.Contains(3);
        document.ToggleBreakpoint(3);

        // Assert
        Assert.That(afterFirst, Is.True);
        Assert.That(document.Breakpoints, Is.Empty);
        Assert.That(raised, Is.EqualTo(2));
    }

    [Test]
    public void ToggleBreakpoint_LineBelowOne_IsIgnored()
    {
        // Arrange
        XsltDocumentViewModel document = Create();

        // Act
        document.ToggleBreakpoint(0);

        // Assert
        Assert.That(document.Breakpoints, Is.Empty);
    }

    [Test]
    public void ClearBreakpoints_SomeSet_RemovesThemAll()
    {
        // Arrange
        XsltDocumentViewModel document = Create();
        document.ToggleBreakpoint(2);
        document.ToggleBreakpoint(9);

        // Act
        document.ClearBreakpoints();

        // Assert
        Assert.That(document.Breakpoints, Is.Empty);
    }
}
