using System;
using System.Text;
using System.Threading;
using System.Windows;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

// Loads the real XAML and AvalonEdit control on an STA thread: the wiring between the editor and the view model is view code that the
// pure view-model tests cannot reach.
[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class XmlEditorViewTests
{
    private static XmlDocumentViewModel Create(string text) =>
        new XmlDocumentViewModel("Untitled 1", null, text, new UTF8Encoding(false), new DocumentServices(new XmlChecker(), new FakeWorkScheduler()));

    private static XmlEditorView CreateView(DocumentViewModel viewModel)
    {
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        XmlEditorView view = new XmlEditorView { DataContext = viewModel };
        view.Measure(new Size(800, 600));
        view.Arrange(new Rect(0, 0, 800, 600));
        view.UpdateLayout();
        return view;
    }

    [Test]
    public void DataContext_Set_ShowsTheDocumentTextAndHighlightsXml()
    {
        // Arrange / Act
        XmlEditorView view = CreateView(Create("<a>hi</a>"));

        // Assert
        Assert.That(view.Editor.Text, Is.EqualTo("<a>hi</a>"));
        Assert.That(view.Editor.SyntaxHighlighting?.Name, Is.EqualTo("XML"));
    }

    [Test]
    public void Editor_Typed_UpdatesTheViewModelText()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a/>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        view.Editor.Document.Insert(0, "<!-- x -->");

        // Assert
        Assert.That(viewModel.Text, Is.EqualTo("<!-- x --><a/>"));
        Assert.That(viewModel.IsDirty, Is.True);
    }

    [Test]
    public void ViewModelText_ChangedOutsideTheEditor_ReplacesTheEditorText()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a/>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        viewModel.Text = "<b>\n  <c/>\n</b>";

        // Assert
        Assert.That(view.Editor.Text, Is.EqualTo("<b>\n  <c/>\n</b>"));
    }

    [Test]
    public void DataContext_SwitchedBackToAnEarlierDocument_KeepsItsUndoHistory()
    {
        // Arrange
        XmlDocumentViewModel first = Create("<a/>");
        XmlDocumentViewModel second = Create("<b/>");
        XmlEditorView view = CreateView(first);
        view.Editor.Document.Insert(0, "<!--1-->");

        // Act
        view.DataContext = second;
        view.DataContext = first;

        // Assert
        Assert.That(view.Editor.Text, Is.EqualTo("<!--1--><a/>"));
        Assert.That(view.Editor.Document.UndoStack.CanUndo, Is.True);
    }

    [Test]
    public void NavigationRequested_Position_MovesTheCaretThere()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a>\n  <b/>\n</a>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        viewModel.RequestNavigation(2, 4);

        // Assert
        Assert.That(view.Editor.TextArea.Caret.Line, Is.EqualTo(2));
        Assert.That(view.Editor.TextArea.Caret.Column, Is.EqualTo(4));
    }

    [Test]
    public void NavigationRequested_PositionPastTheEnd_IsClampedInsteadOfThrowing()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a/>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        Assert.DoesNotThrow(() => viewModel.RequestNavigation(50, 90));

        // Assert
        Assert.That(view.Editor.TextArea.Caret.Line, Is.EqualTo(1));
    }

    [Test]
    public void DataContext_XsltDocument_UsesTheXsltHighlighting()
    {
        // Arrange
        XsltDocumentViewModel viewModel = new XsltDocumentViewModel("s", null, "<xsl:stylesheet/>", new UTF8Encoding(false), new DocumentServices(new XmlChecker(), new FakeWorkScheduler()));

        // Act
        XmlEditorView view = CreateView(viewModel);

        // Assert
        Assert.That(view.Editor.SyntaxHighlighting?.Name, Is.EqualTo("XSLT"));
    }

    [Test]
    public void NavigationRequested_BeforeTheEditorExists_IsAppliedWhenTheEditorAttaches()
    {
        // Arrange: the error list asks to show a position in a document whose tab has not been shown yet
        XmlDocumentViewModel viewModel = Create("<a>\n  <b/>\n</a>");
        viewModel.RequestNavigation(2, 4);

        // Act
        XmlEditorView view = CreateView(viewModel);
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => { }));

        // Assert
        Assert.That(view.Editor.TextArea.Caret.Line, Is.EqualTo(2));
        Assert.That(view.Editor.TextArea.Caret.Column, Is.EqualTo(4));
        Assert.That(viewModel.TryTakePendingNavigation(out _, out _), Is.False, "the pending request was consumed");
    }

    [TestCase("xml", "<a/>", "XML")]
    [TestCase("html", "<p/>", "HTML")]
    [TestCase("text", "plain", null)]
    public void OutputView_Output_ShowsReadOnlyTextWithHighlightingForItsMethod(string method, string text, string? highlighting)
    {
        // Arrange
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        // Act
        OutputView view = new OutputView { DataContext = new OutputViewModel("Result", text, method) };

        // Assert
        Assert.That(view.Viewer.Text, Is.EqualTo(text));
        Assert.That(view.Viewer.IsReadOnly, Is.True);
        Assert.That(view.Viewer.SyntaxHighlighting?.Name, Is.EqualTo(highlighting));
    }

    [Test]
    public void CaretMoved_InTheEditor_IsReportedToTheViewModel()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a>\n  <b/>\n</a>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        view.Editor.TextArea.Caret.Location = new ICSharpCode.AvalonEdit.Document.TextLocation(2, 4);

        // Assert
        Assert.That(viewModel.CaretPosition, Is.EqualTo((2, 4)));
    }

    [Test]
    public void NavigationRequested_WithoutFocus_MovesTheCaretButLeavesFocusAlone()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a>\n  <b/>\n</a>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        viewModel.RequestNavigation(2, 3, takeFocus: false);

        // Assert
        Assert.That(view.Editor.TextArea.Caret.Line, Is.EqualTo(2));
        Assert.That(view.Editor.TextArea.IsKeyboardFocused, Is.False);
    }
}
