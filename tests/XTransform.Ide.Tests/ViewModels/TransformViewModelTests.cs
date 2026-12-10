using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class TransformViewModelTests
{
    private static readonly OutputViewMode[] s_previewPreviewSource = { OutputViewMode.Preview, OutputViewMode.Preview, OutputViewMode.Source };
    private static readonly bool[] s_profiledThenNot = { true, false };
    private static readonly string[] s_outputTitles = { "Result", "x/page.html" };
    private static readonly string[] s_rerunSources = { "<a/>", "<changed/>" };

    private FakeFileService _files = null!;
    private FakeMessageService _messages = null!;
    private FakeWorkScheduler _scheduler = null!;
    private FakeTransformService _service = null!;
    private FakeXPathService _xpath = null!;
    private MainViewModel _main = null!;
    private TransformViewModel _transform = null!;

    [SetUp]
    public void SetUp()
    {
        _files = new FakeFileService();
        _scheduler = new FakeWorkScheduler();
        _service = new FakeTransformService();
        _xpath = new FakeXPathService();
        _messages = new FakeMessageService();
        _main = new MainViewModel(_files, new FakeFileDialogService(), _messages, new DocumentServices(new XmlChecker(), _scheduler), _service, _xpath);
        _transform = _main.Transform;
    }

    private void OpenPair()
    {
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument!.Text = "<a/>";
        _main.NewXsltCommand.Execute(null);
        _main.ActiveDocument!.Text = "<xsl:stylesheet/>";
    }

    // ── Choosing the source and the stylesheet ────────────────────────────────

    [Test]
    public void Selection_ActiveTabChanges_SourceAndStylesheetFollowTheActiveTabByKind()
    {
        // Arrange / Act
        OpenPair();

        // Assert
        Assert.That(_transform.SourceDocument, Is.SameAs(_main.Documents[0]));
        Assert.That(_transform.StylesheetDocument, Is.SameAs(_main.Documents[1]));
        Assert.That(_transform.Sources, Is.EqualTo(new[] { _main.Documents[0] }));
        Assert.That(_transform.Stylesheets, Is.EqualTo(new[] { _main.Documents[1] }));
        Assert.That(_transform.RunCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void Selection_ASecondXmlTabIsActivated_SourceMovesToIt()
    {
        // Arrange
        OpenPair();

        // Act
        _main.NewXmlCommand.Execute(null);

        // Assert
        Assert.That(_transform.SourceDocument, Is.SameAs(_main.ActiveDocument));
        Assert.That(_transform.Sources, Has.Count.EqualTo(2));
    }

    [Test]
    public void Selection_ChosenDocumentClosed_IsClearedAndRunIsDisabled()
    {
        // Arrange
        OpenPair();

        // Act
        _messages.Choice = SaveChoice.Discard;
        _main.TryClose(_main.Documents[0]);

        // Assert
        Assert.That(_transform.SourceDocument, Is.Null);
        Assert.That(_transform.RunCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void Run_NothingChosen_CannotExecute()
    {
        // Arrange / Act / Assert
        Assert.That(_transform.RunCommand.CanExecute(null), Is.False);
    }

    // ── Running ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Run_Success_ShowsThePrincipalResultAndTimingAndSendsTheEditorsTexts()
    {
        // Arrange
        OpenPair();
        _main.Documents[0].MarkSaved(System.IO.Path.GetFullPath("in.xml"));

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_service.Requests, Has.Count.EqualTo(1));
        Assert.That(_service.Requests[0].SourceText, Is.EqualTo("<a/>"));
        Assert.That(_service.Requests[0].StylesheetText, Is.EqualTo("<xsl:stylesheet/>"));
        Assert.That(_service.Requests[0].SourcePath, Is.EqualTo(System.IO.Path.GetFullPath("in.xml")));
        Assert.That(_service.Requests[0].StylesheetPath, Is.Null);
        Assert.That(_transform.Outputs, Has.Count.EqualTo(1));
        Assert.That(_transform.Outputs[0].Text, Is.EqualTo("<out/>"));
        Assert.That(_transform.SelectedOutput, Is.SameAs(_transform.Outputs[0]));
        Assert.That(_transform.Status, Does.StartWith("Transformed in 5 ms"));
    }

    [Test]
    public async Task Run_ResultDocuments_GetTheirOwnOutputsAfterThePrincipal()
    {
        // Arrange
        OpenPair();
        _service.Result = new TransformResult(true, false, "<main/>", "xml", new[] { new ResultDocument("x/page.html", "<html/>", "html") },
            Array.Empty<TransformDiagnostic>(), TimeSpan.Zero);

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_transform.Outputs.Select(o => o.Title), Is.EqualTo(s_outputTitles));
        Assert.That(_transform.Outputs[1].HighlightingName, Is.EqualTo("HTML"));
    }

    [Test]
    public async Task Run_Failure_ClearsOldOutputAndListsTheErrors()
    {
        // Arrange
        OpenPair();
        await _transform.RunCommand.ExecuteAsync(null);
        _service.Result = new TransformResult(false, false, string.Empty, "xml", Array.Empty<ResultDocument>(),
            new[] { new TransformDiagnostic(TransformSeverity.Error, "XTSE0010", "bad", TransformOrigin.Stylesheet, null, 3, 5) }, TimeSpan.Zero);

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_transform.Outputs, Is.Empty);
        Assert.That(_transform.Diagnostics, Has.Count.EqualTo(1));
        Assert.That(_transform.Status, Is.EqualTo("Failed: 1 error"));
    }

    [Test]
    public async Task Run_MessagesAndSuccess_StatusCountsTheMessages()
    {
        // Arrange
        OpenPair();
        _service.Result = new TransformResult(true, false, "<o/>", "xml", Array.Empty<ResultDocument>(),
            new[] { new TransformDiagnostic(TransformSeverity.Message, string.Empty, "hi", TransformOrigin.Stylesheet, null, 1, 1) }, TimeSpan.Zero);

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_transform.Status, Does.EndWith("1 message"));
    }

    [Test]
    public async Task Run_Cancelled_ReportsCancelledAndKeepsNoOutput()
    {
        // Arrange
        OpenPair();
        _service.Gate = new TaskCompletionSource<TransformResult>();
        Task running = _transform.RunCommand.ExecuteAsync(null);
        Assert.That(_transform.RunCommand.CanExecute(null), Is.False, "a run is in progress");

        // Act
        _transform.RunCancelCommand.Execute(null);
        await running;

        // Assert
        Assert.That(_transform.Status, Is.EqualTo("Cancelled"));
        Assert.That(_transform.Outputs, Is.Empty);
    }

    // ── Automatic runs ────────────────────────────────────────────────────────

    [Test]
    public void AutoRun_Off_EditingDoesNotScheduleARun()
    {
        // Arrange
        OpenPair();
        int before = _scheduler.ScheduledCount;

        // Act
        _main.Documents[0].Text = "<b/>";

        // Assert: only the well-formedness check was scheduled
        Assert.That(_scheduler.ScheduledCount - before, Is.EqualTo(1));
    }

    [Test]
    public void AutoRun_On_EditingSchedulesOneRunAfterThePauseAndRunsTheLatestText()
    {
        // Arrange
        OpenPair();
        _transform.AutoRun = true;
        _scheduler.Flush();
        _service.Requests.Clear();

        // Act
        _main.Documents[0].Text = "<b/>";
        _main.Documents[0].Text = "<c/>";
        _scheduler.Flush();

        // Assert
        Assert.That(_service.Requests, Has.Count.EqualTo(1));
        Assert.That(_service.Requests[0].SourceText, Is.EqualTo("<c/>"));
    }

    [Test]
    public void AutoRun_TurnedOff_CancelsAPendingRun()
    {
        // Arrange
        OpenPair();
        _transform.AutoRun = true;
        _main.Documents[0].Text = "<b/>";

        // Act
        _transform.AutoRun = false;
        _scheduler.Flush();

        // Assert
        Assert.That(_service.Requests, Is.Empty);
    }

    [Test]
    public async Task AutoRun_EditedWhileRunning_RunsAgainOnceTheRunFinishes()
    {
        // Arrange
        OpenPair();
        _transform.AutoRun = true;
        _scheduler.Flush();
        _service.Requests.Clear();
        _service.Gate = new TaskCompletionSource<TransformResult>();
        Task running = _transform.RunCommand.ExecuteAsync(null);

        // Act
        _main.Documents[0].Text = "<changed/>";
        _service.Gate.SetResult(FakeTransformService.Ok("<o/>"));
        await running;
        _service.Gate = null;
        _scheduler.Flush();

        // Assert
        Assert.That(_service.Requests.Select(r => r.SourceText), Is.EqualTo(s_rerunSources));
    }

    // ── The Source / Preview choice ───────────────────────────────────────────

    private async Task RunHtml()
    {
        _service.Result = new TransformResult(true, false, "<html/>", "html", new[] { new ResultDocument("p.html", "<html/>", "html"), new ResultDocument("d.xml", "<d/>", "xml") },
            Array.Empty<TransformDiagnostic>(), TimeSpan.Zero);
        await _transform.RunCommand.ExecuteAsync(null);
    }

    [Test]
    public async Task Run_NothingChosenYet_HtmlResultsStartAsSource()
    {
        // Arrange
        OpenPair();

        // Act
        await RunHtml();

        // Assert
        Assert.That(_transform.PreviewHtml, Is.False);
        Assert.That(_transform.Outputs.Select(o => o.ViewMode), Is.All.EqualTo(OutputViewMode.Source));
    }

    [Test]
    public async Task Run_AfterChoosingPreview_NextHtmlResultsStartAsPreviewButOtherMethodsDoNot()
    {
        // Arrange
        OpenPair();
        await RunHtml();
        _transform.Outputs[0].ChooseViewMode(OutputViewMode.Preview);

        // Act
        await RunHtml();

        // Assert
        Assert.That(_transform.PreviewHtml, Is.True);
        Assert.That(_transform.Outputs.Select(o => o.ViewMode), Is.EqualTo(s_previewPreviewSource));
    }

    [Test]
    public async Task Run_PreviewChosenThenSourceChosen_GoesBackToSource()
    {
        // Arrange
        OpenPair();
        await RunHtml();
        _transform.Outputs[0].ChooseViewMode(OutputViewMode.Preview);
        await RunHtml();
        _transform.Outputs[0].ChooseViewMode(OutputViewMode.Source);

        // Act
        await RunHtml();

        // Assert
        Assert.That(_transform.Outputs.Select(o => o.ViewMode), Is.All.EqualTo(OutputViewMode.Source));
    }

    [Test]
    public async Task Run_PreviewFallsBackToSource_DoesNotForgetTheChoice()
    {
        // Arrange
        OpenPair();
        await RunHtml();
        _transform.Outputs[0].ChooseViewMode(OutputViewMode.Preview);
        await RunHtml();

        // Act
        _transform.Outputs[0].ViewMode = OutputViewMode.Source;

        // Assert
        Assert.That(_transform.PreviewHtml, Is.True);
    }

    [Test]
    public void Settings_PreviewChoice_IsCapturedAndRestored()
    {
        // Arrange
        _transform.PreviewHtml = true;
        AppSettings captured = _main.CaptureSettings();
        MainViewModel fresh = new MainViewModel(_files, new FakeFileDialogService(), _messages, new DocumentServices(new XmlChecker(), _scheduler), _service, _xpath);

        // Act
        fresh.ApplySettings(captured);

        // Assert
        Assert.That(captured.PreviewHtml, Is.True);
        Assert.That(fresh.Transform.PreviewHtml, Is.True);
    }

    // ── Output commands and navigation (on the main view model) ───────────────

    [Test]
    public void OpenOutputInNewTab_Output_OpensItsTextInAnUntitledDocument()
    {
        // Arrange
        OpenPair();

        // Act
        _main.OpenOutputInNewTabCommand.Execute(new OutputViewModel("Result", "<r/>", "xml"));

        // Assert
        Assert.That(_main.ActiveDocument!.Text, Is.EqualTo("<r/>"));
        Assert.That(_main.ActiveDocument.FilePath, Is.Null);
        Assert.That(_main.ActiveDocument.IsDirty, Is.False);
    }

    [Test]
    public void SaveOutputAs_Output_WritesUtf8WithoutBomAndSuggestsAnExtensionFromTheMethod()
    {
        // Arrange
        OpenPair();
        FakeFileDialogService dialogs = new FakeFileDialogService();
        MainViewModel main = new MainViewModel(_files, dialogs, new FakeMessageService(), new DocumentServices(new XmlChecker(), _scheduler), _service, _xpath);
        main.NewXmlCommand.Execute(null);
        string target = System.IO.Path.GetFullPath("out.html");
        dialogs.SaveAnswers.Enqueue(target);

        // Act
        main.SaveOutputAsCommand.Execute(new OutputViewModel("Result", "<html/>", "html"));

        // Assert
        Assert.That(dialogs.LastSuggestedName, Is.EqualTo("Untitled 1-result.html"));
        Assert.That(_files.Files[target].Text, Is.EqualTo("<html/>"));
        Assert.That(_files.Files[target].Encoding.GetPreamble(), Is.Empty);
    }

    [Test]
    public void GoToTransformDiagnostic_ErrorInTheStylesheet_ActivatesTheStylesheetAndAsksToShowThePosition()
    {
        // Arrange
        OpenPair();
        DocumentViewModel stylesheet = _transform.StylesheetDocument!;
        _main.ActiveDocument = _main.Documents[0];

        // Act
        _main.GoToTransformDiagnosticCommand.Execute(new TransformDiagnostic(TransformSeverity.Error, "XTSE0010", "x", TransformOrigin.Stylesheet, null, 4, 7));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(stylesheet));
        Assert.That(stylesheet.TryTakePendingNavigation(out int line, out int column), Is.True, "no editor is showing it yet, so the request waits");
        Assert.That((line, column), Is.EqualTo((4, 7)));
    }

    [Test]
    public void GoToTransformDiagnostic_ErrorInTheSource_ActivatesTheSource()
    {
        // Arrange
        OpenPair();

        // Act
        _main.GoToTransformDiagnosticCommand.Execute(new TransformDiagnostic(TransformSeverity.Error, string.Empty, "x", TransformOrigin.Source, null, 2, 1));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(_transform.SourceDocument));
    }

    [Test]
    public void GoToTransformDiagnostic_ErrorInAnOpenIncludedModule_ActivatesThatDocument()
    {
        // Arrange
        OpenPair();
        string module = System.IO.Path.GetFullPath("lib.xsl");
        _files.Files[module] = new FileContent("<xsl:stylesheet/>", new UTF8Encoding(false));
        _main.OpenRecentCommand.Execute(module);
        DocumentViewModel lib = _main.ActiveDocument!;
        _main.ActiveDocument = _main.Documents[0];

        // Act
        _main.GoToTransformDiagnosticCommand.Execute(new TransformDiagnostic(TransformSeverity.Error, "X", "x", TransformOrigin.Stylesheet, new Uri(module).AbsoluteUri, 2, 1));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(lib));
    }

    [Test]
    public void GoToTransformDiagnostic_ModuleNotOpen_DoesNothing()
    {
        // Arrange
        OpenPair();
        DocumentViewModel before = _main.ActiveDocument!;

        // Act
        _main.GoToTransformDiagnosticCommand.Execute(new TransformDiagnostic(TransformSeverity.Error, "X", "x", TransformOrigin.Stylesheet, "file:///nowhere/lib.xsl", 2, 1));

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(before));
    }

    // ── Local files in the preview ────────────────────────────────────────────

    [Test]
    public async Task Run_SavedDocuments_OutputsGetTheStylesheetFolderThenTheSourceFolder()
    {
        // Arrange
        string temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xt-vm-" + System.IO.Path.GetRandomFileName());
        string xml = System.IO.Path.Combine(temp, "src-dir", "in.xml");
        string xsl = System.IO.Path.Combine(temp, "xsl-dir", "t.xsl");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(xml)!);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(xsl)!);
        _files.ChangeExternally(xml, "<a/>");
        _files.ChangeExternally(xsl, "<xsl:stylesheet/>");
        _main.OpenRecentCommand.Execute(xml);
        _main.OpenRecentCommand.Execute(xsl);

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        System.IO.Directory.Delete(temp, recursive: true);

        // Assert
        Assert.That(_transform.Outputs[0].LocalFolders, Is.EqualTo(new[] { System.IO.Path.GetDirectoryName(xsl), System.IO.Path.GetDirectoryName(xml) }));
    }

    [Test]
    public async Task Run_UnsavedDocuments_HaveNoFolders()
    {
        // Arrange
        OpenPair();

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_transform.Outputs[0].LocalFolders, Is.Empty);
    }

    [Test]
    public async Task Run_LocalFilesUnticked_NextOutputsForbidThemAndTheChoiceIsRemembered()
    {
        // Arrange
        OpenPair();
        await _transform.RunCommand.ExecuteAsync(null);
        bool initially = _transform.PreviewLocalFiles;
        _transform.Outputs[0].ChooseLocalFiles(false);

        // Act
        await _transform.RunCommand.ExecuteAsync(null);
        AppSettings captured = _main.CaptureSettings();
        MainViewModel fresh = new MainViewModel(_files, new FakeFileDialogService(), _messages, new DocumentServices(new XmlChecker(), _scheduler), _service, _xpath);
        fresh.ApplySettings(captured);

        // Assert
        Assert.That(initially, Is.True);
        Assert.That(_transform.PreviewLocalFiles, Is.False);
        Assert.That(_transform.Outputs[0].AllowLocalFiles, Is.False);
        Assert.That(captured.PreviewLocalFiles, Is.False);
        Assert.That(fresh.Transform.PreviewLocalFiles, Is.False);
    }

    // ── Run once with profiling (Ctrl+F5) ─────────────────────────────────────

    private static ProfileReport OneEntry() =>
        new ProfileReport(new[] { new ProfileEntry("t", false, null, 3, 1, 2, TimeSpan.FromMilliseconds(4), TimeSpan.FromMilliseconds(3)) });

    [Test]
    public void RunProfiled_CheckboxOff_ProfilesThatRunOnlyAndLeavesTheCheckbox()
    {
        // Arrange
        OpenPair();
        _service.Result = FakeTransformService.Ok("<out/>") with { Profile = OneEntry() };

        // Act
        _transform.RunProfiledCommand.Execute(null);
        _service.Result = FakeTransformService.Ok("<out/>");
        _transform.RunCommand.Execute(null);

        // Assert
        Assert.That(_service.Requests.Select(r => r.Profile), Is.EqualTo(s_profiledThenNot));
        Assert.That(_transform.Profile, Is.False);
        Assert.That(_transform.Profiling.Rows, Is.Empty, "the plain run cleared the table");
    }

    [Test]
    public void RunProfiled_CheckboxOn_StillProfilesAndKeepsTheCheckbox()
    {
        // Arrange
        OpenPair();
        _transform.Profile = true;

        // Act
        _transform.RunProfiledCommand.Execute(null);
        _transform.RunCommand.Execute(null);

        // Assert
        Assert.That(_service.Requests.Select(r => r.Profile), Is.All.True);
        Assert.That(_transform.Profile, Is.True);
    }

    [Test]
    public void RunProfiled_NothingChosen_CannotExecuteAndLeavesNoFlagBehind()
    {
        // Arrange / Act
        bool before = _transform.RunProfiledCommand.CanExecute(null);
        _transform.RunProfiledCommand.Execute(null);
        OpenPair();
        _transform.RunCommand.Execute(null);

        // Assert
        Assert.That(before, Is.False);
        Assert.That(_service.Requests.Single().Profile, Is.False);
    }

    [Test]
    public async Task RunProfiled_WhileARunIsGoing_CannotExecuteAndLeavesNoFlagBehind()
    {
        // Arrange
        OpenPair();
        _service.Gate = new TaskCompletionSource<TransformResult>();
        Task running = _transform.RunCommand.ExecuteAsync(null);

        // Act
        bool during = _transform.RunProfiledCommand.CanExecute(null);
        _transform.RunProfiledCommand.Execute(null);
        _transform.RunCancelCommand.Execute(null);
        await running;
        _service.Gate = null;
        _transform.RunCommand.Execute(null);

        // Assert
        Assert.That(during, Is.False);
        Assert.That(_service.Requests.Select(r => r.Profile), Is.All.False);
    }

    [Test]
    public void RunProfiled_AfterARunEnds_CanExecuteAgain()
    {
        // Arrange
        OpenPair();

        // Act / Assert
        Assert.That(_transform.RunProfiledCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void ProfileShown_OneOffRunWithAProfile_IsRaisedOnce()
    {
        // Arrange
        OpenPair();
        _service.Result = FakeTransformService.Ok("<out/>") with { Profile = OneEntry() };
        int raised = 0;
        _transform.ProfileShown += (_, _) => raised++;

        // Act
        _transform.RunProfiledCommand.Execute(null);

        // Assert
        Assert.That(raised, Is.EqualTo(1));
        Assert.That(_transform.Profiling.Rows, Has.Count.EqualTo(1));
    }

    [Test]
    public void ProfileShown_NormalRunWithTheCheckboxOn_IsNotRaised()
    {
        // Arrange
        OpenPair();
        _transform.Profile = true;
        _service.Result = FakeTransformService.Ok("<out/>") with { Profile = OneEntry() };
        int raised = 0;
        _transform.ProfileShown += (_, _) => raised++;

        // Act
        _transform.RunCommand.Execute(null);

        // Assert
        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void ProfileShown_OneOffRunThatFails_IsNotRaised()
    {
        // Arrange
        OpenPair();
        _service.Result = new TransformResult(false, false, string.Empty, "xml", Array.Empty<ResultDocument>(), Array.Empty<TransformDiagnostic>(), TimeSpan.Zero);
        int raised = 0;
        _transform.ProfileShown += (_, _) => raised++;

        // Act
        _transform.RunProfiledCommand.Execute(null);

        // Assert
        Assert.That(raised, Is.EqualTo(0));
    }

    // ── Profiling ─────────────────────────────────────────────────────────────

    [Test]
    public async Task Run_ProfileTicked_AsksForAProfileAndShowsIt()
    {
        // Arrange
        OpenPair();
        _transform.Profile = true;
        ProfileReport report = new ProfileReport(new[] { new ProfileEntry("t", false, null, 3, 1, 2, TimeSpan.FromMilliseconds(4), TimeSpan.FromMilliseconds(3)) });
        _service.Result = FakeTransformService.Ok("<out/>") with { Profile = report };

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_service.Requests.Single().Profile, Is.True);
        Assert.That(_transform.Profiling.Rows.Single().Calls, Is.EqualTo(2));
        Assert.That(_transform.Status, Does.Contain("Profile tab"));
    }

    [Test]
    public async Task Run_ProfileNotTicked_SendsNoProfileRequestAndClearsTheOldTable()
    {
        // Arrange
        OpenPair();
        _transform.Profiling.Show(new ProfileReport(new[] { new ProfileEntry("t", false, null, 3, 1, 2, TimeSpan.Zero, TimeSpan.Zero) }));

        // Act
        await _transform.RunCommand.ExecuteAsync(null);

        // Assert
        Assert.That(_service.Requests.Single().Profile, Is.False);
        Assert.That(_transform.Profiling.Rows, Is.Empty);
    }

    [Test]
    public void GoToProfileEntry_Template_ActivatesTheStylesheetAtItsDeclaration()
    {
        // Arrange
        OpenPair();
        DocumentViewModel stylesheet = _transform.StylesheetDocument!;
        _main.ActiveDocument = _main.Documents[0];
        ProfileRowViewModel row = new ProfileRowViewModel(new ProfileEntry("t", false, null, 6, 4, 1, TimeSpan.Zero, TimeSpan.Zero), TimeSpan.Zero);

        // Act
        _main.GoToProfileEntryCommand.Execute(row);

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(stylesheet));
        Assert.That(stylesheet.TryTakePendingNavigation(out int line, out int column), Is.True);
        Assert.That((line, column), Is.EqualTo((6, 4)));
    }

    [Test]
    public void GoToProfileEntry_ModuleNotOpen_DoesNothing()
    {
        // Arrange
        OpenPair();
        DocumentViewModel before = _main.ActiveDocument!;
        ProfileRowViewModel row = new ProfileRowViewModel(new ProfileEntry("t", false, "file:///nowhere/lib.xsl", 6, 4, 1, TimeSpan.Zero, TimeSpan.Zero), TimeSpan.Zero);

        // Act
        _main.GoToProfileEntryCommand.Execute(row);

        // Assert
        Assert.That(_main.ActiveDocument, Is.SameAs(before));
    }
}
