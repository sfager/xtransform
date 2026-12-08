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

    private static XmlEditorView CreateView(XmlDocumentViewModel viewModel)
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
}
