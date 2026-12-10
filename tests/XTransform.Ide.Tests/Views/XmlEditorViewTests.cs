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
    private static readonly int[] s_two = { 2 };

    private static XmlDocumentViewModel Create(string text) =>
        new XmlDocumentViewModel("Untitled 1", null, text, new UTF8Encoding(false), new DocumentServices(new XmlChecker(), new FakeWorkScheduler()));

    private static readonly int[] s_three = { 3 };

    private static XmlEditorView CreateView(DocumentViewModel viewModel)
    {
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        XmlEditorView view = new XmlEditorView { DataContext = viewModel };
        view.Measure(new Size(800, 600));
        view.Arrange(new Rect(0, 0, 800, 600));
        view.UpdateLayout();
        return view;
    }

    private static XsltDocumentViewModel CreateStylesheet(string text) =>
        new XsltDocumentViewModel("a.xsl", null, text, new UTF8Encoding(false), new DocumentServices(new XmlChecker(), new FakeWorkScheduler()));

    [Test]
    public void BreakpointStrip_StylesheetShown_IsVisibleAndXmlIsNot()
    {
        // Arrange / Act
        XmlEditorView stylesheetView = CreateView(CreateStylesheet("<xsl:stylesheet/>"));
        XmlEditorView xmlView = CreateView(Create("<a/>"));

        // Assert
        Assert.That(stylesheetView.BreakpointStrip.Visibility, Is.EqualTo(Visibility.Visible));
        Assert.That(xmlView.BreakpointStrip.Visibility, Is.EqualTo(Visibility.Collapsed));
    }

    [Test]
    public void IsReadOnly_SetOnTheViewModel_LocksAndUnlocksTheEditor()
    {
        // Arrange
        XsltDocumentViewModel viewModel = CreateStylesheet("<xsl:stylesheet/>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        viewModel.IsReadOnly = true;
        bool locked = view.Editor.IsReadOnly;
        viewModel.IsReadOnly = false;

        // Assert
        Assert.That(locked, Is.True);
        Assert.That(view.Editor.IsReadOnly, Is.False);
    }

    [Test]
    public void Debugging_BreakpointAndPausedLine_AreAcceptedWithoutDisturbingTheText()
    {
        // Arrange
        XsltDocumentViewModel viewModel = CreateStylesheet("<a>\n<b/>\n</a>");
        XmlEditorView view = CreateView(viewModel);

        // Act
        viewModel.ToggleBreakpoint(2);
        viewModel.CurrentDebugLine = 2;
        view.UpdateLayout();
        viewModel.CurrentDebugLine = null;

        // Assert
        Assert.That(view.Editor.Text, Is.EqualTo("<a>\n<b/>\n</a>"));
        Assert.That(viewModel.Breakpoints, Is.EqualTo(s_two));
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
    public void ViewModelEdit_SmallChangeFromOutside_ReplacesOnlyThatPartKeepsTheCaretAndIsOneUndoStep()
    {
        // Arrange
        XmlDocumentViewModel viewModel = Create("<a>\n  <i id=\"1\"/>\n  <i id=\"2\"/>\n</a>");
        XmlEditorView view = CreateView(viewModel);
        view.Editor.TextArea.Caret.Offset = view.Editor.Document.TextLength - 2;
        int caretFromEnd = view.Editor.Document.TextLength - view.Editor.TextArea.Caret.Offset;

        // Act: a grid edit changes the first id.
        viewModel.ApplyEdit(new TextEdit(13, 1, "9"));

        // Assert
        Assert.That(view.Editor.Text, Is.EqualTo("<a>\n  <i id=\"9\"/>\n  <i id=\"2\"/>\n</a>"));
        Assert.That(view.Editor.Document.TextLength - view.Editor.TextArea.Caret.Offset, Is.EqualTo(caretFromEnd));

        // Act
        view.Editor.Undo();

        // Assert
        Assert.That(view.Editor.Text, Is.EqualTo("<a>\n  <i id=\"1\"/>\n  <i id=\"2\"/>\n</a>"));
    }

    [TestCase("abc", "abc", 3, 0, 0)]
    [TestCase("abcd", "abXd", 2, 1, 1)]
    [TestCase("abcd", "abd", 2, 1, 0)]
    [TestCase("abd", "abcd", 2, 0, 1)]
    [TestCase("aaa", "aaaa", 3, 0, 1)]
    [TestCase("", "xy", 0, 0, 2)]
    [TestCase("xy", "", 0, 2, 0)]
    public void ChangedRange_TwoTexts_ReturnsTheDifferingMiddle(string before, string after, int start, int oldLength, int newLength)
    {
        // Arrange / Act
        (int s, int o, int n) = XmlEditorView.ChangedRange(before, after);

        // Assert
        Assert.That((s, o, n), Is.EqualTo((start, oldLength, newLength)));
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
