using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.Tests.Services;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

// Watches and the breakpoint list of the Debug tab, with the real engine running under the view model.
[TestFixture]
internal sealed class DebugWatchTests
{
    private static readonly int[] s_threeAndSix = { 3, 6 };

    private MainViewModel _main = null!;
    private DebugViewModel _debug = null!;
    private XsltDocumentViewModel _stylesheet = null!;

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
        _main.ActiveDocument!.Text = "<d/>";
        _main.NewXsltCommand.Execute(null);
        _stylesheet = (XsltDocumentViewModel)_main.ActiveDocument!;
        _stylesheet.Text = DebugEvaluationTests.Stylesheet;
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

    private void Watch(string expression)
    {
        _debug.NewWatch = expression;
        _debug.AddWatchCommand.Execute(null);
    }

    [Test]
    public void AddWatch_BlankText_CannotExecute()
    {
        // Arrange
        _debug.NewWatch = "   ";

        // Act / Assert
        Assert.That(_debug.AddWatchCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void AddWatch_WhenNotDebugging_ListsItWithNotPausedAndClearsTheBox()
    {
        // Arrange / Act
        Watch(" . ");

        // Assert
        Assert.That(_debug.Watches.Select(w => w.Expression), Is.EqualTo(Enumerable.Repeat(".", 1)));
        Assert.That(_debug.Watches[0].Value, Is.EqualTo(DebugEvaluation.NotPaused.Text));
        Assert.That(_debug.NewWatch, Is.Empty);
    }

    [Test]
    public async Task Pause_WithWatches_EvaluatesThemAtEachPauseAndShowsErrors()
    {
        // Arrange
        Watch("string(.)");
        Watch("$nope");
        _stylesheet.ToggleBreakpoint(6);

        // Act
        Task run = _debug.StartOrContinueCommand.ExecuteAsync(null);
        WaitFor(() => _debug.State == DebugState.Paused, "the first pause");
        WaitFor(() => _debug.Watches[0].Value.Contains('1', StringComparison.Ordinal), "the first value");
        WaitFor(() => _debug.Watches[1].IsError, "the error");
        string first = _debug.Watches[0].Value;
        string error = _debug.Watches[1].Value;
        await _debug.StepIntoCommand.ExecuteAsync(null);
        WaitFor(() => _debug.State == DebugState.Paused && _debug.Watches[0].Value.Contains('2', StringComparison.Ordinal), "the value at the next pause");
        string second = _debug.Watches[0].Value;
        _debug.StopCommand.Execute(null);
        await run;

        // Assert
        Assert.That(first, Does.Contain("1"));
        Assert.That(error, Does.StartWith("XPST0008"));
        Assert.That(second, Does.Contain("2"));
        Assert.That(_debug.Watches[0].Value, Is.EqualTo(DebugEvaluation.NotPaused.Text));
    }

    [Test]
    public async Task AddWatch_WhilePaused_EvaluatesAtOnce()
    {
        // Arrange
        _stylesheet.ToggleBreakpoint(6);
        Task run = _debug.StartOrContinueCommand.ExecuteAsync(null);
        WaitFor(() => _debug.State == DebugState.Paused, "the pause");

        // Act
        Watch("f:twice(21)");
        WaitFor(() => _debug.Watches[0].Value.Contains("42", StringComparison.Ordinal), "the value");
        _debug.StopCommand.Execute(null);
        await run;

        // Assert
        Assert.That(_debug.Watches[0].IsError, Is.False);
    }

    [Test]
    public void RemoveWatch_Watch_LeavesTheOthers()
    {
        // Arrange
        Watch("1");
        Watch("2");

        // Act
        _debug.RemoveWatchCommand.Execute(_debug.Watches[0]);

        // Assert
        Assert.That(_debug.Watches.Select(w => w.Expression), Is.EqualTo(Enumerable.Repeat("2", 1)));
    }

    [Test]
    public void Breakpoints_SetInADocument_AreListedAndConditionsEditThroughTheRow()
    {
        // Arrange
        _stylesheet.ToggleBreakpoint(6);
        _stylesheet.ToggleBreakpoint(3);

        // Act
        BreakpointRowViewModel row = _debug.Breakpoints.Single(b => b.Line == 6);
        row.Condition = ". = 2";

        // Assert
        Assert.That(_debug.Breakpoints.Select(b => b.Line), Is.EqualTo(s_threeAndSix));
        Assert.That(_stylesheet.ConditionOf(6), Is.EqualTo(". = 2"));
        Assert.That(_debug.Breakpoints.Single(b => b.Line == 6), Is.SameAs(row), "the row being edited is kept");
    }

    [Test]
    public void Breakpoints_ConditionChangedInTheDocument_ShowsInTheRow()
    {
        // Arrange
        _stylesheet.ToggleBreakpoint(6);

        // Act
        _stylesheet.SetCondition(6, "a");

        // Assert
        Assert.That(_debug.Breakpoints.Single().Condition, Is.EqualTo("a"));
    }

    [Test]
    public void Breakpoints_Cleared_LeavesTheList()
    {
        // Arrange
        _stylesheet.ToggleBreakpoint(6);

        // Act
        _stylesheet.ToggleBreakpoint(6);

        // Assert
        Assert.That(_debug.Breakpoints, Is.Empty);
    }

    [Test]
    public async Task Debug_ConditionalBreakpoint_PausesOnlyWhereItIsTrue()
    {
        // Arrange
        _stylesheet.ToggleBreakpoint(6);
        _stylesheet.SetCondition(6, ". = 3");

        // Act
        Task run = _debug.StartOrContinueCommand.ExecuteAsync(null);
        WaitFor(() => _debug.State == DebugState.Paused, "the pause");
        string context = _debug.Context ?? string.Empty;
        await _debug.StartOrContinueCommand.ExecuteAsync(null);
        await run;

        // Assert
        Assert.That(context, Does.Contain("3"));
        Assert.That(_debug.State, Is.EqualTo(DebugState.Idle));
    }
}
