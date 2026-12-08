using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class MainViewModelTests
{
    private static readonly string s_a = Path.GetFullPath("a.xml");
    private static readonly string s_b = Path.GetFullPath("b.xsl");

    private FakeFileService _files = null!;
    private FakeFileDialogService _dialogs = null!;
    private FakeMessageService _messages = null!;
    private FakeWorkScheduler _scheduler = null!;
    private FakeTransformService _transform = null!;
    private DocumentServices _services = null!;
    private MainViewModel _viewModel = null!;

    [SetUp]
    public void SetUp()
    {
        _files = new FakeFileService();
        _dialogs = new FakeFileDialogService();
        _messages = new FakeMessageService();
        _scheduler = new FakeWorkScheduler();
        _services = new DocumentServices(new XmlChecker(), _scheduler);
        _transform = new FakeTransformService();
        _viewModel = new MainViewModel(_files, _dialogs, _messages, _services, _transform, new FakeXPathService());
        _files.Files[s_a] = new FileContent("<a/>", new UTF8Encoding(true));
        _files.Files[s_b] = new FileContent("<xsl:stylesheet/>", new UTF8Encoding(false));
    }

    private void Open(string path)
    {
        _dialogs.OpenAnswers.Enqueue(path);
        _viewModel.OpenCommand.Execute(null);
    }

    // ── New ───────────────────────────────────────────────────────────────────

    [Test]
    public void NewXml_Executed_AddsCleanUntitledXmlDocumentAndActivatesIt()
    {
        // Arrange / Act
        _viewModel.NewXmlCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.Documents, Has.Count.EqualTo(1));
        Assert.That(_viewModel.ActiveDocument, Is.SameAs(_viewModel.Documents[0]));
        Assert.That(_viewModel.ActiveDocument!.Kind, Is.EqualTo(DocumentKind.Xml));
        Assert.That(_viewModel.ActiveDocument.Title, Is.EqualTo("Untitled 1"));
        Assert.That(_viewModel.ActiveDocument.IsDirty, Is.False);
    }

    [Test]
    public void NewXslt_ExecutedTwice_NumbersUntitledDocumentsAndSeedsAStylesheet()
    {
        // Arrange / Act
        _viewModel.NewXmlCommand.Execute(null);
        _viewModel.NewXsltCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.ActiveDocument!.Kind, Is.EqualTo(DocumentKind.Xslt));
        Assert.That(_viewModel.ActiveDocument.Name, Is.EqualTo("Untitled 2"));
        Assert.That(_viewModel.ActiveDocument.Text, Does.Contain("xsl:stylesheet"));
    }

    // ── Editing ───────────────────────────────────────────────────────────────

    [Test]
    public void Text_Edited_MarksDocumentDirtyAndTitleGetsAsterisk()
    {
        // Arrange
        _viewModel.NewXmlCommand.Execute(null);

        // Act
        _viewModel.ActiveDocument!.Text = "<changed/>";

        // Assert
        Assert.That(_viewModel.ActiveDocument.IsDirty, Is.True);
        Assert.That(_viewModel.ActiveDocument.Title, Is.EqualTo("Untitled 1*"));
        Assert.That(_viewModel.Title, Is.EqualTo("Untitled 1* - XTransform IDE"));
    }

    // ── Open ──────────────────────────────────────────────────────────────────

    [Test]
    public void Open_ExistingFile_AddsCleanDocumentWithFileTextAndEncoding()
    {
        // Arrange / Act
        Open(s_a);

        // Assert
        DocumentViewModel document = _viewModel.ActiveDocument!;
        Assert.That(document.FilePath, Is.EqualTo(s_a));
        Assert.That(document.Text, Is.EqualTo("<a/>"));
        Assert.That(document.IsDirty, Is.False);
        Assert.That(document.Encoding.GetPreamble(), Is.Not.Empty);
        Assert.That(_viewModel.RecentFiles, Is.EqualTo(new[] { s_a }));
    }

    [TestCase("x.xml", DocumentKind.Xml)]
    [TestCase("x.XSL", DocumentKind.Xslt)]
    [TestCase("x.xslt", DocumentKind.Xslt)]
    [TestCase("x.txt", DocumentKind.Xml)]
    public void ForFile_Extension_ChoosesDocumentKind(string name, DocumentKind expected)
    {
        // Arrange / Act
        DocumentViewModel document = DocumentViewModel.ForFile(name, "<x/>", new UTF8Encoding(false), _services);

        // Assert
        Assert.That(document.Kind, Is.EqualTo(expected));
    }

    [Test]
    public void Open_SameFileTwice_ActivatesTheOpenDocumentInsteadOfAddingAnother()
    {
        // Arrange
        Open(s_a);
        Open(s_b);

        // Act
        Open(s_a.ToUpperInvariant());

        // Assert
        Assert.That(_viewModel.Documents, Has.Count.EqualTo(2));
        Assert.That(_viewModel.ActiveDocument!.FilePath, Is.EqualTo(s_a));
    }

    [Test]
    public void Open_DialogCancelled_ChangesNothing()
    {
        // Arrange / Act
        _viewModel.OpenCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.Documents, Is.Empty);
        Assert.That(_messages.Errors, Is.Empty);
    }

    [Test]
    public void Open_MissingFile_ShowsErrorAndAddsNoDocument()
    {
        // Arrange / Act
        Open(Path.GetFullPath("missing.xml"));

        // Assert
        Assert.That(_viewModel.Documents, Is.Empty);
        Assert.That(_messages.Errors, Has.Count.EqualTo(1));
        Assert.That(_messages.Errors[0], Is.EqualTo("Cannot open file"));
    }

    [Test]
    public void OpenRecent_Path_OpensIt()
    {
        // Arrange / Act
        _viewModel.OpenRecentCommand.Execute(s_a);

        // Assert
        Assert.That(_viewModel.ActiveDocument!.FilePath, Is.EqualTo(s_a));
    }

    [Test]
    public void RecentFiles_MoreThanTenOpened_KeepsTenMostRecentFirstWithoutDuplicates()
    {
        // Arrange
        for (int i = 0; i < 12; i++)
        {
            string path = Path.GetFullPath("f" + i + ".xml");
            _files.Files[path] = new FileContent("<f/>", new UTF8Encoding(false));
            Open(path);
        }

        // Act: saving the active document (the last one opened) puts it first again
        string first = Path.GetFullPath("f11.xml");
        _viewModel.ActiveDocument!.Text = "<f2/>";
        _viewModel.SaveCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.RecentFiles, Has.Count.EqualTo(10));
        Assert.That(_viewModel.RecentFiles[0], Is.EqualTo(first));
        Assert.That(_viewModel.RecentFiles.Distinct().Count(), Is.EqualTo(10));
        Assert.That(_viewModel.RecentFiles, Does.Not.Contain(Path.GetFullPath("f0.xml")));
    }

    // ── Save ──────────────────────────────────────────────────────────────────

    [Test]
    public void Save_DocumentWithFile_WritesTextWithOriginalEncodingAndClearsDirty()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";

        // Act
        _viewModel.SaveCommand.Execute(null);

        // Assert
        Assert.That(_files.Files[s_a].Text, Is.EqualTo("<edited/>"));
        Assert.That(_files.Files[s_a].Encoding.GetPreamble(), Is.Not.Empty);
        Assert.That(_viewModel.ActiveDocument.IsDirty, Is.False);
        Assert.That(_viewModel.ActiveDocument.Title, Is.EqualTo("a.xml"));
    }

    [Test]
    public void Save_UntitledDocument_AsksForNameThenWritesAndRenames()
    {
        // Arrange
        _viewModel.NewXmlCommand.Execute(null);
        string target = Path.GetFullPath("new.xml");
        _dialogs.SaveAnswers.Enqueue(target);

        // Act
        _viewModel.SaveCommand.Execute(null);

        // Assert
        Assert.That(_dialogs.LastSuggestedName, Is.EqualTo("Untitled 1"));
        Assert.That(_files.Files.ContainsKey(target), Is.True);
        Assert.That(_viewModel.ActiveDocument!.FilePath, Is.EqualTo(target));
        Assert.That(_viewModel.ActiveDocument.Title, Is.EqualTo("new.xml"));
        Assert.That(_viewModel.Title, Is.EqualTo("new.xml - XTransform IDE"));
    }

    [Test]
    public void Save_SaveDialogCancelled_LeavesDocumentDirtyAndUnwritten()
    {
        // Arrange
        _viewModel.NewXmlCommand.Execute(null);
        _viewModel.ActiveDocument!.Text = "<x/>";

        // Act
        _viewModel.SaveCommand.Execute(null);

        // Assert
        Assert.That(_files.Writes, Is.Empty);
        Assert.That(_viewModel.ActiveDocument.IsDirty, Is.True);
    }

    [Test]
    public void SaveAs_Executed_WritesToNewPathAndDocumentFollowsIt()
    {
        // Arrange
        Open(s_a);
        string copy = Path.GetFullPath("copy.xml");
        _dialogs.SaveAnswers.Enqueue(copy);

        // Act
        _viewModel.SaveAsCommand.Execute(null);

        // Assert
        Assert.That(_files.Files.ContainsKey(copy), Is.True);
        Assert.That(_viewModel.ActiveDocument!.FilePath, Is.EqualTo(copy));
        Assert.That(_viewModel.RecentFiles[0], Is.EqualTo(copy));
    }

    [Test]
    public void Save_WriteFails_ShowsErrorAndKeepsDocumentDirty()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";
        _files.FailWrites = true;

        // Act
        _viewModel.SaveCommand.Execute(null);

        // Assert
        Assert.That(_messages.Errors, Has.Count.EqualTo(1));
        Assert.That(_messages.Errors[0], Is.EqualTo("Cannot save file"));
        Assert.That(_viewModel.ActiveDocument.IsDirty, Is.True);
    }

    // ── Close ─────────────────────────────────────────────────────────────────

    [Test]
    public void Close_CleanDocument_RemovesItWithoutAskingAndActivatesNeighbour()
    {
        // Arrange
        Open(s_a);
        Open(s_b);

        // Act
        _viewModel.CloseCommand.Execute(null);

        // Assert
        Assert.That(_messages.Prompts, Is.Empty);
        Assert.That(_viewModel.Documents, Has.Count.EqualTo(1));
        Assert.That(_viewModel.ActiveDocument!.FilePath, Is.EqualTo(s_a));
    }

    [Test]
    public void Close_LastDocument_LeavesNoActiveDocument()
    {
        // Arrange
        Open(s_a);

        // Act
        _viewModel.CloseCommand.Execute(_viewModel.ActiveDocument);

        // Assert
        Assert.That(_viewModel.ActiveDocument, Is.Null);
        Assert.That(_viewModel.Title, Is.EqualTo("XTransform IDE"));
    }

    [Test]
    public void Close_DirtyDocumentAndUserSaves_WritesThenCloses()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";
        _messages.Choice = SaveChoice.Save;

        // Act
        _viewModel.CloseCommand.Execute(null);

        // Assert
        Assert.That(_files.Files[s_a].Text, Is.EqualTo("<edited/>"));
        Assert.That(_viewModel.Documents, Is.Empty);
    }

    [Test]
    public void Close_DirtyDocumentAndUserDiscards_ClosesWithoutWriting()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";
        _messages.Choice = SaveChoice.Discard;

        // Act
        _viewModel.CloseCommand.Execute(null);

        // Assert
        Assert.That(_files.Writes, Is.Empty);
        Assert.That(_viewModel.Documents, Is.Empty);
    }

    [Test]
    public void Close_DirtyDocumentAndUserCancels_KeepsDocumentOpen()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";
        _messages.Choice = SaveChoice.Cancel;

        // Act
        _viewModel.CloseCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.Documents, Has.Count.EqualTo(1));
        Assert.That(_viewModel.ActiveDocument!.IsDirty, Is.True);
    }

    [Test]
    public void Close_DirtyDocumentUserSavesButSaveFails_KeepsDocumentOpen()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";
        _messages.Choice = SaveChoice.Save;
        _files.FailWrites = true;

        // Act
        _viewModel.CloseCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.Documents, Has.Count.EqualTo(1));
    }

    [Test]
    public void TryCloseAll_CleanFirstDirtySecondAndUserCancels_ReturnsFalseAndKeepsOnlyTheDirtyOne()
    {
        // Arrange
        Open(s_a);
        Open(s_b);
        _viewModel.Documents[1].Text = "<2/>";
        _messages.Choice = SaveChoice.Cancel;

        // Act
        bool closed = _viewModel.TryCloseAll();

        // Assert
        Assert.That(closed, Is.False);
        Assert.That(_viewModel.Documents, Has.Count.EqualTo(1));
        Assert.That(_viewModel.Documents[0].FilePath, Is.EqualTo(s_b));
    }

    [Test]
    public void Exit_AllDocumentsClean_RaisesExitRequested()
    {
        // Arrange
        Open(s_a);
        bool raised = false;
        _viewModel.ExitRequested += (_, _) => raised = true;

        // Act
        _viewModel.ExitCommand.Execute(null);

        // Assert
        Assert.That(raised, Is.True);
    }

    [Test]
    public void Exit_UserCancelsSavePrompt_DoesNotRaiseExitRequested()
    {
        // Arrange
        Open(s_a);
        _viewModel.ActiveDocument!.Text = "<edited/>";
        bool raised = false;
        _viewModel.ExitRequested += (_, _) => raised = true;

        // Act
        _viewModel.ExitCommand.Execute(null);

        // Assert
        Assert.That(raised, Is.False);
    }

    // ── Command availability ──────────────────────────────────────────────────

    [Test]
    public void Commands_NoActiveDocument_SaveSaveAsAndCloseCannotExecute()
    {
        // Arrange / Act / Assert
        Assert.That(_viewModel.SaveCommand.CanExecute(null), Is.False);
        Assert.That(_viewModel.SaveAsCommand.CanExecute(null), Is.False);
        Assert.That(_viewModel.CloseCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void Commands_DocumentBecomesActive_SaveCommandsBecomeExecutable()
    {
        // Arrange
        int raised = 0;
        _viewModel.SaveCommand.CanExecuteChanged += (_, _) => raised++;

        // Act
        _viewModel.NewXmlCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.SaveCommand.CanExecute(null), Is.True);
        Assert.That(raised, Is.GreaterThan(0));
    }
}
