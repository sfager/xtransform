using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class EditingCommandTests
{
    private FakeMessageService _messages = null!;
    private FakeWorkScheduler _scheduler = null!;
    private MainViewModel _viewModel = null!;

    [SetUp]
    public void SetUp()
    {
        _messages = new FakeMessageService();
        _scheduler = new FakeWorkScheduler();
        _viewModel = new MainViewModel(
            new FakeFileService(),
            new FakeFileDialogService(),
            _messages,
            new DocumentServices(new XmlChecker(), _scheduler),
            new FakeTransformService(),
            new FakeXPathService());
        _viewModel.NewXmlCommand.Execute(null);
    }

    [Test]
    public void PrettyPrint_WellFormedDocument_ReplacesTextAndMarksItDirty()
    {
        // Arrange
        _viewModel.ActiveDocument!.Text = "<a><b/></a>";
        _viewModel.ActiveDocument.MarkSaved(Path.GetFullPath("a.xml"));

        // Act
        _viewModel.PrettyPrintCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.ActiveDocument.Text.Replace("\r\n", "\n"), Is.EqualTo("<a>\n  <b />\n</a>"));
        Assert.That(_viewModel.ActiveDocument.IsDirty, Is.True);
        Assert.That(_viewModel.Status, Is.EqualTo("Formatted a.xml"));
    }

    [Test]
    public void PrettyPrint_MalformedDocument_ShowsErrorAndLeavesTextAlone()
    {
        // Arrange
        _viewModel.ActiveDocument!.Text = "<a><b></a>";

        // Act
        _viewModel.PrettyPrintCommand.Execute(null);

        // Assert
        Assert.That(_viewModel.ActiveDocument.Text, Is.EqualTo("<a><b></a>"));
        Assert.That(_messages.Errors, Has.Count.EqualTo(1));
        Assert.That(_messages.Errors[0], Is.EqualTo("Cannot format"));
    }

    [Test]
    public void PrettyPrint_NoDocument_CannotExecute()
    {
        // Arrange
        _viewModel.CloseCommand.Execute(null);

        // Act / Assert
        Assert.That(_viewModel.PrettyPrintCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void GoToDiagnostic_Diagnostic_AsksTheActiveEditorToShowIt()
    {
        // Arrange
        NavigationRequestedEventArgs? received = null;
        _viewModel.ActiveDocument!.NavigationRequested += (_, e) => received = e;

        // Act
        _viewModel.GoToDiagnosticCommand.Execute(new DocumentDiagnostic("bad", 4, 9));

        // Assert
        Assert.That(received!.Line, Is.EqualTo(4));
        Assert.That(received.Column, Is.EqualTo(9));
    }

    [Test]
    public void GoToDiagnostic_NoPosition_DoesNothing()
    {
        // Arrange
        bool raised = false;
        _viewModel.ActiveDocument!.NavigationRequested += (_, _) => raised = true;

        // Act
        _viewModel.GoToDiagnosticCommand.Execute(new DocumentDiagnostic("bad", 0, 0));

        // Assert
        Assert.That(raised, Is.False);
    }

    [Test]
    public void WordWrap_Toggled_RaisesPropertyChanged()
    {
        // Arrange
        bool raised = false;
        _viewModel.PropertyChanged += (_, e) => raised |= e.PropertyName == nameof(MainViewModel.WordWrap);

        // Act
        _viewModel.WordWrap = true;

        // Assert
        Assert.That(raised, Is.True);
        Assert.That(_viewModel.WordWrap, Is.True);
    }
}
