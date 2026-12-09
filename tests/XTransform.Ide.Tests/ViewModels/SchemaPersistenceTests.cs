using System.IO;
using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class SchemaPersistenceTests
{
    private FakeFileService _files = null!;
    private FakeFileDialogService _dialogs = null!;
    private FakeWorkScheduler _scheduler = null!;
    private MainViewModel _main = null!;
    private string _doc = null!;
    private string _xsd = null!;

    [SetUp]
    public void SetUp()
    {
        _files = new FakeFileService();
        _dialogs = new FakeFileDialogService();
        _scheduler = new FakeWorkScheduler();
        _main = Create();
        _doc = Path.GetFullPath("order.xml");
        _xsd = Path.GetFullPath("order.xsd");
        _files.ChangeExternally(_doc, "<order/>");
    }

    private MainViewModel Create() => new MainViewModel(_files, _dialogs, new FakeMessageService(), new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());

    [Test]
    public void CaptureSettings_SchemaAssignedToAFile_RecordsIt()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_doc);
        _dialogs.SchemaAnswers.Enqueue(_xsd);

        // Act
        _main.AssignSchemaCommand.Execute(null);
        AppSettings captured = _main.CaptureSettings();

        // Assert
        Assert.That(captured.SchemaAssignments, Has.Count.EqualTo(1));
        Assert.That(captured.SchemaAssignments[0].Document, Is.EqualTo(_doc));
        Assert.That(captured.SchemaAssignments[0].Schemas, Is.EqualTo(Enumerable.Repeat(_xsd, 1)));
    }

    [Test]
    public void OpenFile_AfterApplyingSettings_RestoresTheAssignedSchema()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_doc);
        _dialogs.SchemaAnswers.Enqueue(_xsd);
        _main.AssignSchemaCommand.Execute(null);
        AppSettings captured = _main.CaptureSettings();
        MainViewModel fresh = Create();
        fresh.ApplySettings(captured);

        // Act
        fresh.OpenRecentCommand.Execute(_doc);

        // Assert
        Assert.That(fresh.ActiveDocument!.SchemaPaths, Is.EqualTo(Enumerable.Repeat(_xsd, 1)));
    }

    [Test]
    public void ClearSchema_AfterAssigning_ForgetsIt()
    {
        // Arrange
        _main.OpenRecentCommand.Execute(_doc);
        _dialogs.SchemaAnswers.Enqueue(_xsd);
        _main.AssignSchemaCommand.Execute(null);

        // Act
        _main.ClearSchemaCommand.Execute(null);

        // Assert
        Assert.That(_main.CaptureSettings().SchemaAssignments, Is.Empty);
    }

    [Test]
    public void AssignSchema_UnsavedDocument_IsNotRecordedUntilSaved()
    {
        // Arrange
        _main.NewXmlCommand.Execute(null);
        _dialogs.SchemaAnswers.Enqueue(_xsd);
        _main.AssignSchemaCommand.Execute(null);
        Assert.That(_main.CaptureSettings().SchemaAssignments, Is.Empty);
        string saved = Path.GetFullPath("new.xml");
        _dialogs.SaveAnswers.Enqueue(saved);

        // Act
        _main.SaveCommand.Execute(null);

        // Assert
        SchemaAssignment assignment = _main.CaptureSettings().SchemaAssignments.Single();
        Assert.That(assignment.Document, Is.EqualTo(saved));
        Assert.That(assignment.Schemas, Is.EqualTo(Enumerable.Repeat(_xsd, 1)));
    }

    [Test]
    public void ApplySettings_AssignmentForAFileThatNoLongerExists_IsDropped()
    {
        // Arrange
        AppSettings settings = new AppSettings();
        settings.SchemaAssignments.Add(new SchemaAssignment { Document = Path.GetFullPath("gone.xml"), Schemas = { _xsd } });
        settings.SchemaAssignments.Add(new SchemaAssignment { Document = _doc, Schemas = { _xsd } });

        // Act
        _main.ApplySettings(settings);

        // Assert
        Assert.That(_main.CaptureSettings().SchemaAssignments.Select(a => a.Document), Is.EqualTo(Enumerable.Repeat(_doc, 1)));
    }

    [Test]
    public void AssignSchema_MoreThanTheLimit_ForgetsTheOldest()
    {
        // Arrange
        for (int i = 0; i < 101; i++)
        {
            string path = Path.GetFullPath("f" + i + ".xml");
            _files.ChangeExternally(path, "<a/>");
            _main.OpenRecentCommand.Execute(path);
            _dialogs.SchemaAnswers.Enqueue(_xsd);
            _main.AssignSchemaCommand.Execute(null);
        }

        // Act
        var documents = _main.CaptureSettings().SchemaAssignments.Select(a => a.Document).ToList();

        // Assert
        Assert.That(documents, Has.Count.EqualTo(100));
        Assert.That(documents, Does.Not.Contain(Path.GetFullPath("f0.xml")));
        Assert.That(documents, Does.Contain(Path.GetFullPath("f100.xml")));
    }
}
