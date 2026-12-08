using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class PolishTests
{
    private static readonly string[] s_historyIn = { "//a", "//b" };

    private FakeFileService _files = null!;
    private FakeMessageService _messages = null!;
    private FakeWorkScheduler _scheduler = null!;
    private MainViewModel _main = null!;
    private string _path = null!;

    [SetUp]
    public void SetUp()
    {
        _files = new FakeFileService();
        _messages = new FakeMessageService();
        _scheduler = new FakeWorkScheduler();
        _main = new MainViewModel(_files, new FakeFileDialogService(), _messages, new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());
        _path = System.IO.Path.GetFullPath("doc.xml");
        _files.ChangeExternally(_path, "<a/>");
    }

    // ── Settings ──────────────────────────────────────────────────────────────

    [Test]
    public void CaptureSettings_ThenApplyToAFreshViewModel_RestoresRecentFilesWrapAndHistory()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _main.WordWrap = true;
        _main.XPath.History.Add("//x");
        AppSettings captured = _main.CaptureSettings();
        MainViewModel fresh = new MainViewModel(_files, new FakeFileDialogService(), _messages, new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());

        // Act
        fresh.ApplySettings(captured);

        // Assert
        Assert.That(fresh.WordWrap, Is.True);
        Assert.That(fresh.RecentFiles, Is.EqualTo(Enumerable.Repeat(_path, 1)));
        Assert.That(fresh.XPath.History, Is.EqualTo(Enumerable.Repeat("//x", 1)));
    }

    [Test]
    public void ApplySettings_RecentFileThatNoLongerExists_IsDropped()
    {
        // Arrange
        AppSettings settings = new AppSettings();
        settings.RecentFiles.Add(_path);
        settings.RecentFiles.Add(System.IO.Path.GetFullPath("gone.xml"));

        // Act
        _main.ApplySettings(settings);

        // Assert
        Assert.That(_main.RecentFiles, Is.EqualTo(Enumerable.Repeat(_path, 1)));
    }

    [Test]
    public void ApplySettings_MoreThanTheLimit_KeepsTheMostRecent()
    {
        // Arrange
        AppSettings settings = new AppSettings();
        for (int i = 0; i < 15; i++)
        {
            string p = System.IO.Path.GetFullPath("f" + i + ".xml");
            _files.ChangeExternally(p, "<a/>");
            settings.RecentFiles.Add(p);
        }

        settings.XPathHistory.AddRange(Enumerable.Range(0, 30).Select(i => "//e" + i));

        // Act
        _main.ApplySettings(settings);

        // Assert
        Assert.That(_main.RecentFiles, Has.Count.EqualTo(10));
        Assert.That(_main.RecentFiles[0], Does.EndWith("f0.xml"));
        Assert.That(_main.XPath.History, Has.Count.EqualTo(20));
    }

    [Test]
    public void ApplySettings_History_IsKeptInOrder()
    {
        // Arrange
        AppSettings settings = new AppSettings();
        settings.XPathHistory.AddRange(s_historyIn);

        // Act
        _main.ApplySettings(settings);

        // Assert
        Assert.That(_main.XPath.History, Is.EqualTo(s_historyIn));
    }

    // ── Command line and drag and drop ────────────────────────────────────────

    [Test]
    public void OpenFiles_Paths_OpensEachOnceAndSkipsBlanks()
    {
        // Arrange
        string second = System.IO.Path.GetFullPath("two.xsl");
        _files.ChangeExternally(second, "<xsl:stylesheet/>");

        // Act
        _main.OpenFiles(new[] { _path, string.Empty, second, _path });

        // Assert
        Assert.That(_main.Documents.Select(d => d.FilePath), Is.EqualTo(new[] { _path, second }.AsEnumerable()));
        Assert.That(_main.ActiveDocument!.FilePath, Is.EqualTo(_path), "the repeated path re-activates the first document");
    }

    [Test]
    public void OpenFiles_MissingFile_ReportsAnErrorAndStillOpensTheOthers()
    {
        // Arrange / Act
        _main.OpenFiles(new[] { System.IO.Path.GetFullPath("nope.xml"), _path });

        // Assert
        Assert.That(_messages.Errors, Is.EqualTo(Enumerable.Repeat("Cannot open file", 1)));
        Assert.That(_main.Documents, Has.Count.EqualTo(1));
    }

    // ── Changes made outside the IDE ──────────────────────────────────────────

    [Test]
    public void CheckExternalChanges_Untouched_AsksNothing()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);

        // Act
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_messages.Confirms, Is.Empty);
    }

    [Test]
    public void CheckExternalChanges_OwnSave_IsNotMistakenForAnOutsideChange()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _main.ActiveDocument!.Text = "<edited/>";
        _main.SaveCommand.Execute(null);

        // Act
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_messages.Confirms, Is.Empty);
    }

    [Test]
    public void CheckExternalChanges_ChangedAndUserSaysReload_ReplacesTheTextAndLeavesItClean()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _files.ChangeExternally(_path, "<new/>");
        _messages.ConfirmAnswer = true;

        // Act
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_main.ActiveDocument!.Text, Is.EqualTo("<new/>"));
        Assert.That(_main.ActiveDocument.IsDirty, Is.False);
        Assert.That(_messages.Confirms.Single(), Does.Not.Contain("unsaved"));
    }

    [Test]
    public void CheckExternalChanges_ChangedWhileDirty_WarnsThatEditsWillBeLost()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _main.ActiveDocument!.Text = "<mine/>";
        _files.ChangeExternally(_path, "<theirs/>");
        _messages.ConfirmAnswer = true;

        // Act
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_messages.Confirms.Single(), Does.Contain("unsaved changes"));
        Assert.That(_main.ActiveDocument.Text, Is.EqualTo("<theirs/>"));
    }

    [Test]
    public void CheckExternalChanges_ChangedAndUserDeclines_KeepsTheTextMarksItDirtyAndAsksOnlyOnce()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _files.ChangeExternally(_path, "<new/>");
        _messages.ConfirmAnswer = false;

        // Act
        _main.CheckExternalChanges();
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_main.ActiveDocument!.Text, Is.EqualTo("<a/>"));
        Assert.That(_main.ActiveDocument.IsDirty, Is.True, "it now differs from the disk");
        Assert.That(_messages.Confirms, Has.Count.EqualTo(1));
    }

    [Test]
    public void CheckExternalChanges_ChangedAgainAfterDeclining_AsksAgain()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _files.ChangeExternally(_path, "<v2/>");
        _main.CheckExternalChanges();

        // Act
        _files.ChangeExternally(_path, "<v3/>");
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_messages.Confirms, Has.Count.EqualTo(2));
    }

    [Test]
    public void CheckExternalChanges_FileDeleted_MarksTheDocumentDirtyAndSaysSoOnce()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_path);
        _files.DeleteExternally(_path);

        // Act
        _main.CheckExternalChanges();
        _main.ActiveDocument!.IsDirty = false;
        _main.CheckExternalChanges();

        // Assert
        Assert.That(_main.Status, Does.Contain("no longer exists"));
        Assert.That(_main.ActiveDocument.IsDirty, Is.False, "not asked about again");
        Assert.That(_messages.Confirms, Is.Empty);
    }

    [Test]
    public void CheckExternalChanges_UntitledDocument_IsIgnored()
    {
        // Arrange
        _main.NewXmlCommand.Execute(null);

        // Act / Assert
        Assert.DoesNotThrow(() => _main.CheckExternalChanges());
        Assert.That(_messages.Confirms, Is.Empty);
    }

    // ── Moving between documents ──────────────────────────────────────────────

    [Test]
    public void NextAndPreviousDocument_Cycle()
    {
        // Arrange
        _main.NewXmlCommand.Execute(null);
        _main.NewXmlCommand.Execute(null);
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument = _main.Documents[0];

        // Act / Assert
        _main.NextDocumentCommand.Execute(null);
        Assert.That(_main.ActiveDocument, Is.SameAs(_main.Documents[1]));
        _main.PreviousDocumentCommand.Execute(null);
        _main.PreviousDocumentCommand.Execute(null);
        Assert.That(_main.ActiveDocument, Is.SameAs(_main.Documents[2]), "previous from the first wraps to the last");
        _main.NextDocumentCommand.Execute(null);
        Assert.That(_main.ActiveDocument, Is.SameAs(_main.Documents[0]), "next from the last wraps to the first");
    }

    [Test]
    public void NextDocument_OneDocument_DoesNothing()
    {
        // Arrange
        _main.NewXmlCommand.Execute(null);

        // Act / Assert
        Assert.DoesNotThrow(() => _main.NextDocumentCommand.Execute(null));
    }
}
