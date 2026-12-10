using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Folding;
using XTransform.Ide.Services;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>
/// The editor for one document. It keeps a <see cref="TextDocument"/> per view model so each document keeps its own undo history when
/// tabs switch, copies edits to <see cref="DocumentViewModel.Text"/>, and shows folding and the diagnostics.
/// </summary>
internal sealed partial class XmlEditorView : System.Windows.Controls.UserControl
{
    // View-layer cache: weakly keyed, so a closed document's text and undo history go with it.
    private static readonly ConditionalWeakTable<DocumentViewModel, TextDocument> s_documents = new ConditionalWeakTable<DocumentViewModel, TextDocument>();

    private readonly DiagnosticRenderer _diagnosticRenderer;
    private readonly BreakpointMargin _breakpointMargin = new BreakpointMargin { Visibility = Visibility.Collapsed };

    // The strip for breakpoints; visible only while a stylesheet is shown.
    internal BreakpointMargin BreakpointStrip => _breakpointMargin;

    private readonly DebugLineRenderer _debugLine;
    private readonly DispatcherTimer _foldingTimer;
    private DocumentViewModel? _viewModel;
    private FoldingManager? _folding;
    private bool _copying;

    /// <summary>Initializes the view.</summary>
    public XmlEditorView()
    {
        InitializeComponent();
        _diagnosticRenderer = new DiagnosticRenderer(Editor.TextArea.TextView);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_diagnosticRenderer);
        _debugLine = new DebugLineRenderer(Editor.TextArea.TextView);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_debugLine);
        Editor.TextArea.LeftMargins.Insert(0, _breakpointMargin);
        _breakpointMargin.LineClicked += OnBreakpointClicked;
        Editor.TextArea.TextEntered += OnTextEntered;
        Editor.TextArea.Caret.PositionChanged += OnCaretMoved;
        _foldingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _foldingTimer.Tick += (_, _) => UpdateFolding();
        DataContextChanged += OnDataContextChanged;
        Unloaded += (_, _) => _foldingTimer.Stop();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Detach();
        if (e.NewValue is DocumentViewModel viewModel)
        {
            Attach(viewModel);
        }
    }

    private void Attach(DocumentViewModel viewModel)
    {
        _viewModel = viewModel;
        TextDocument document = s_documents.GetValue(viewModel, vm => new TextDocument(vm.Text));
        Editor.Document = document;
        Editor.SyntaxHighlighting = Highlighting.For(viewModel.Kind);
        document.TextChanged += OnDocumentTextChanged;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.Diagnostics.CollectionChanged += OnDiagnosticsChanged;
        viewModel.NavigationRequested += OnNavigationRequested;
        Editor.IsReadOnly = viewModel.IsReadOnly;
        if (viewModel is XsltDocumentViewModel stylesheet)
        {
            _breakpointMargin.Visibility = Visibility.Visible;
            _breakpointMargin.SetLines(stylesheet.Breakpoints, stylesheet.ConditionalBreakpoints);
            _debugLine.SetLine(stylesheet.CurrentDebugLine);
            stylesheet.BreakpointsChanged += OnBreakpointsChanged;
        }

        if (!viewModel.IsLarge)
        {
            _folding = FoldingManager.Install(Editor.TextArea);
            UpdateFolding();
        }

        _diagnosticRenderer.SetDiagnostics(viewModel.Diagnostics);

        // A request made while this document's tab was being selected (the error list jumping to another document) waits here.
        if (viewModel.TryTakePendingNavigation(out int line, out int column))
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Loaded,
                new Action(() => OnNavigationRequested(viewModel, new NavigationRequestedEventArgs(line, column))));
        }
    }

    private void Detach()
    {
        _foldingTimer.Stop();
        if (_folding is not null)
        {
            FoldingManager.Uninstall(_folding);
            _folding = null;
        }

        if (_viewModel is null)
        {
            return;
        }

        Editor.Document.TextChanged -= OnDocumentTextChanged;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.Diagnostics.CollectionChanged -= OnDiagnosticsChanged;
        _viewModel.NavigationRequested -= OnNavigationRequested;
        if (_viewModel is XsltDocumentViewModel stylesheet)
        {
            stylesheet.BreakpointsChanged -= OnBreakpointsChanged;
        }

        _breakpointMargin.Visibility = Visibility.Collapsed;
        _debugLine.SetLine(null);
        _viewModel = null;
    }

    // Editor to view model.
    private void OnDocumentTextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is null || _copying)
        {
            return;
        }

        _copying = true;
        try
        {
            _viewModel.Text = Editor.Document.Text;
        }
        finally
        {
            _copying = false;
        }

        // Folding is recomputed after a pause; the XML folding strategy re-parses the whole text.
        if (_folding is not null)
        {
            _foldingTimer.Stop();
            _foldingTimer.Start();
        }
    }

    // View model to editor: the text changed from outside the editor (pretty-print).
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is not null && e.PropertyName == nameof(DocumentViewModel.IsReadOnly))
        {
            Editor.IsReadOnly = _viewModel.IsReadOnly;
            return;
        }

        if (_viewModel is XsltDocumentViewModel debugged && e.PropertyName == nameof(XsltDocumentViewModel.CurrentDebugLine))
        {
            _debugLine.SetLine(debugged.CurrentDebugLine);
            return;
        }

        if (_viewModel is null || _copying || e.PropertyName != nameof(DocumentViewModel.Text))
        {
            return;
        }

        if (!string.Equals(Editor.Document.Text, _viewModel.Text, StringComparison.Ordinal))
        {
            _copying = true;
            try
            {
                // Only the part that differs is replaced, as one undo step: the caret and folding elsewhere are left alone.
                string current = Editor.Document.Text;
                (int start, int oldLength, int newLength) = ChangedRange(current, _viewModel.Text);
                Editor.Document.Replace(start, oldLength, _viewModel.Text.Substring(start, newLength));
            }
            finally
            {
                _copying = false;
            }

            UpdateFolding();
        }
    }

    private void OnBreakpointsChanged(object? sender, EventArgs e)
    {
        if (_viewModel is XsltDocumentViewModel stylesheet)
        {
            _breakpointMargin.SetLines(stylesheet.Breakpoints, stylesheet.ConditionalBreakpoints);
        }
    }

    private void OnBreakpointClicked(int line) => (_viewModel as XsltDocumentViewModel)?.ToggleBreakpoint(line);

    // The middle of two texts that differ: what is left after the common start and the common end.
    internal static (int Start, int OldLength, int NewLength) ChangedRange(string oldText, string newText)
    {
        int prefix = 0;
        int shortest = Math.Min(oldText.Length, newText.Length);
        while (prefix < shortest && oldText[prefix] == newText[prefix])
        {
            prefix++;
        }

        int suffix = 0;
        while (suffix < shortest - prefix && oldText[oldText.Length - 1 - suffix] == newText[newText.Length - 1 - suffix])
        {
            suffix++;
        }

        return (prefix, oldText.Length - prefix - suffix, newText.Length - prefix - suffix);
    }

    private void OnDiagnosticsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _diagnosticRenderer.SetDiagnostics(_viewModel.Diagnostics);
        }
    }

    private void OnCaretMoved(object? sender, EventArgs e) =>
        _viewModel?.SetCaret(Editor.TextArea.Caret.Line, Editor.TextArea.Caret.Column);

    private void OnNavigationRequested(object? sender, NavigationRequestedEventArgs e)
    {
        int line = Math.Clamp(e.Line, 1, Editor.Document.LineCount);
        DocumentLine documentLine = Editor.Document.GetLineByNumber(line);
        int column = Math.Clamp(e.Column, 1, documentLine.Length + 1);
        Editor.TextArea.Caret.Location = new TextLocation(line, column);
        Editor.ScrollTo(line, column);
        if (e.TakeFocus)
        {
            Editor.Focus();
        }
    }

    private void UpdateFolding()
    {
        _foldingTimer.Stop();
        if (_folding is null)
        {
            return;
        }

        // The strategy throws on text that is not well-formed; the previous foldings stay until it parses again.
        try
        {
            new XmlFoldingStrategy().UpdateFoldings(_folding, Editor.Document);
        }
        catch (System.Xml.XmlException)
        {
            // Keep the old foldings.
        }
    }

    // Typing ">" after a start tag adds the end tag and leaves the caret between the two.
    private void OnTextEntered(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        if (e.Text != ">")
        {
            return;
        }

        int caret = Editor.CaretOffset;
        int from = Math.Max(0, caret - 1 - 2000); // a start tag is never longer; avoids copying a big document per keystroke
        string before = Editor.Document.GetText(from, caret - 1 - from);
        string? closing = XmlTagCloser.GetClosingTag(before);
        if (closing is not null)
        {
            Editor.Document.Insert(caret, closing);
            Editor.CaretOffset = caret;
        }
    }
}
