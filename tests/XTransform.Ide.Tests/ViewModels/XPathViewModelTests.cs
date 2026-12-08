using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class XPathViewModelTests
{
    private static readonly string[] s_history = { "//b", "//a" };
    private static readonly string[] s_runs = { "//a", "//b", "//a", "//b" };
    private static readonly string[] s_ab = { "//ab" };
    private static readonly string[] s_a = { "//a" };
    private static readonly string[] s_pa = { "//p:a" };
    private static readonly (string, string)[] s_pairs = { ("p", "urn:p") };
    private static readonly NamespaceBinding[] s_bindings = { new NamespaceBinding("p", "urn:p") };

    private FakeWorkScheduler _scheduler = null!;
    private FakeXPathService _service = null!;
    private MainViewModel _main = null!;
    private XPathViewModel _xpath = null!;

    [SetUp]
    public void SetUp()
    {
        _scheduler = new FakeWorkScheduler();
        _service = new FakeXPathService();
        _main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), _service);
        _xpath = _main.XPath;
    }

    private void OpenSource(string text = "<a/>")
    {
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument!.Text = text;
    }

    private static XPathQueryResult Items(params XPathItem[] items) => new XPathQueryResult(items, null, false, TimeSpan.FromMilliseconds(3));

    [Test]
    public void Source_ActiveXmlTab_IsFollowedAndAStylesheetTabIsIgnored()
    {
        // Arrange / Act
        OpenSource();
        _main.NewXsltCommand.Execute(null);

        // Assert
        Assert.That(_xpath.SourceDocument, Is.SameAs(_main.Documents[0]));
        Assert.That(_xpath.Sources, Is.EqualTo(_main.Documents.Take(1)));
    }

    [Test]
    public void Source_Closed_IsClearedAndRunIsDisabled()
    {
        // Arrange
        OpenSource();
        _xpath.Expression = "//a";
        _main.Documents[0].MarkSaved(System.IO.Path.GetFullPath("x.xml"));

        // Act
        _main.TryClose(_main.Documents[0]);

        // Assert
        Assert.That(_xpath.SourceDocument, Is.Null);
        Assert.That(_xpath.RunCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void Namespaces_SourceChosen_AreFilledFromTheRootAndRefreshReplacesEdits()
    {
        // Arrange
        _service.RootNamespaces.Add(new NamespaceBinding("p", "urn:p"));

        // Act
        OpenSource();
        _xpath.Namespaces[0].Uri = "edited";
        _xpath.RefreshNamespacesCommand.Execute(null);

        // Assert
        Assert.That(_xpath.Namespaces.Select(n => (n.Prefix, n.Uri)), Is.EqualTo(s_pairs));
    }

    [Test]
    public void Run_NoExpression_CannotExecute()
    {
        // Arrange / Act
        OpenSource();

        // Assert
        Assert.That(_xpath.RunCommand.CanExecute(null), Is.False);
        _xpath.Expression = "//a";
        Assert.That(_xpath.RunCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task Run_Success_ListsItemsSendsEditorTextAndBindingsAndRemembersTheExpression()
    {
        // Arrange
        _service.RootNamespaces.Add(new NamespaceBinding("p", "urn:p"));
        OpenSource("<a/>");
        _xpath.Expression = "//p:a";
        _service.Result = Items(new XPathItem(1, "element", "v", "<a/>", 1, 2));

        // Act
        await _xpath.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_service.Requests.Single().SourceText, Is.EqualTo("<a/>"));
        Assert.That(_service.Requests.Single().Expression, Is.EqualTo("//p:a"));
        Assert.That(_service.Requests.Single().Namespaces, Is.EqualTo(s_bindings));
        Assert.That(_xpath.Results, Has.Count.EqualTo(1));
        Assert.That(_xpath.Status, Is.EqualTo("1 item in 3 ms"));
        Assert.That(_xpath.History, Is.EqualTo(s_pa));
    }

    [Test]
    public async Task Run_SelectedResult_ShowsTheNodeXmlOrTheAtomicValue()
    {
        // Arrange
        OpenSource();
        _xpath.Expression = "x";
        _service.Result = Items(new XPathItem(1, "element", "v", "<a>v</a>", 1, 1), new XPathItem(2, "xs:integer", "42", null, 0, 0));
        await _xpath.RunCommand.ExecuteAsync(null);

        // Act / Assert
        _xpath.SelectedResult = _xpath.Results[0];
        Assert.That(_xpath.SelectedDetail, Is.EqualTo("<a>v</a>"));
        _xpath.SelectedResult = _xpath.Results[1];
        Assert.That(_xpath.SelectedDetail, Is.EqualTo("42"));
    }

    [Test]
    public async Task Run_StaticError_ClearsResultsShowsCodeAndPositionAndIsNotRemembered()
    {
        // Arrange
        OpenSource();
        _xpath.Expression = "//a";
        _service.Result = Items(new XPathItem(1, "element", "v", "<a/>", 1, 1));
        await _xpath.RunCommand.ExecuteAsync(null);
        _xpath.Expression = "//[";
        _service.Result = new XPathQueryResult(Array.Empty<XPathItem>(), new XPathError("XPST0003", "bad", true, 2, 1, false, 0, 0), false, TimeSpan.Zero);

        // Act
        await _xpath.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_xpath.Results, Is.Empty);
        Assert.That(_xpath.Status, Is.EqualTo("XPST0003: bad (at position 3)"));
        Assert.That(_xpath.Error, Is.Not.Null);
        Assert.That(_xpath.History, Is.EqualTo(s_a));
    }

    [Test]
    public async Task Run_SameExpressionTwice_MovesItToTheFrontWithoutDuplicates()
    {
        // Arrange
        OpenSource();
        foreach (string expression in s_runs)
        {
            _xpath.Expression = expression;
            await _xpath.RunCommand.ExecuteAsync(null);
        }

        // Assert
        Assert.That(_xpath.History, Is.EqualTo(s_history));
    }

    [Test]
    public async Task Run_Cancelled_ReportsCancelled()
    {
        // Arrange
        OpenSource();
        _xpath.Expression = "//a";
        _service.Gate = new TaskCompletionSource<XPathQueryResult>();
        Task running = _xpath.RunCommand.ExecuteAsync(null);

        // Act
        _xpath.RunCancelCommand.Execute(null);
        await running;

        // Assert
        Assert.That(_xpath.Status, Is.EqualTo("Cancelled"));
    }

    [Test]
    public void Live_Off_EditingTheExpressionSchedulesNothing()
    {
        // Arrange
        OpenSource();
        int before = _scheduler.ScheduledCount;

        // Act
        _xpath.Expression = "//a";

        // Assert
        Assert.That(_scheduler.ScheduledCount, Is.EqualTo(before));
    }

    [Test]
    public void Live_On_OneEvaluationAfterThePauseWithTheLatestExpression()
    {
        // Arrange
        OpenSource();
        _xpath.LiveEvaluate = true;
        _scheduler.Flush();
        _service.Requests.Clear();

        // Act
        _xpath.Expression = "//a";
        _xpath.Expression = "//ab";
        _scheduler.Flush();

        // Assert
        Assert.That(_service.Requests.Select(r => r.Expression), Is.EqualTo(s_ab));
    }

    [Test]
    public void Live_On_EditingTheSourceReevaluates()
    {
        // Arrange
        OpenSource();
        _xpath.Expression = "//a";
        _xpath.LiveEvaluate = true;
        _scheduler.Flush();
        _service.Requests.Clear();

        // Act
        _main.Documents[0].Text = "<changed/>";
        _scheduler.Flush();

        // Assert
        Assert.That(_service.Requests.Single().SourceText, Is.EqualTo("<changed/>"));
    }

    [Test]
    public void Live_TurnedOff_CancelsAPendingEvaluation()
    {
        // Arrange
        OpenSource();
        _xpath.Expression = "//a";
        _xpath.LiveEvaluate = true;
        _service.Requests.Clear();

        // Act
        _xpath.LiveEvaluate = false;
        _scheduler.Flush();

        // Assert
        Assert.That(_service.Requests, Is.Empty);
    }

    [Test]
    public void UseHistory_Entry_PutsItInTheExpressionBox()
    {
        // Arrange / Act
        _xpath.UseHistoryCommand.Execute("//old");

        // Assert
        Assert.That(_xpath.Expression, Is.EqualTo("//old"));
    }

    [Test]
    public void GoToXPathResult_NodeWithPosition_ActivatesTheSourceAndRequestsNavigation()
    {
        // Arrange
        OpenSource();
        DocumentViewModel source = _xpath.SourceDocument!;
        _main.NewXsltCommand.Execute(null);

        // Act
        _main.GoToXPathResultCommand.Execute(new XPathItem(1, "element", "v", "<a/>", 3, 5));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(source));
        Assert.That(source.TryTakePendingNavigation(out int line, out int column), Is.True);
        Assert.That((line, column), Is.EqualTo((3, 5)));
    }

    [Test]
    public void GoToXPathResult_AtomicValue_DoesNothing()
    {
        // Arrange
        OpenSource();
        _main.NewXsltCommand.Execute(null);
        DocumentViewModel before = _main.ActiveDocument!;

        // Act
        _main.GoToXPathResultCommand.Execute(new XPathItem(1, "xs:integer", "1", null, 0, 0));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(before));
    }
}
