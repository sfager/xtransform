using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>An open document: its text, where it lives on disk, whether it has unsaved changes and what is wrong with it.</summary>
internal abstract partial class DocumentViewModel : ObservableObject, IDisposable
{
    /// <summary>A document longer than this many characters is not checked live or folded, to keep typing responsive.</summary>
    internal const int LargeDocumentCharacters = 20_000_000;

    /// <summary>How long typing must pause before the text is checked.</summary>
    internal static readonly TimeSpan ValidationDelay = TimeSpan.FromMilliseconds(400);

    private readonly string _untitledName;
    private readonly DocumentServices _services;
    private IDisposable? _pendingCheck;
    private (int Line, int Column)? _pendingNavigation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(Name))]
    private string? _filePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private bool _isDirty;

    [ObservableProperty]
    private string _text;

    [ObservableProperty]
    private string _validationSummary = string.Empty;

    /// <summary>True while the editor must not change the text (the debugger is paused or running).</summary>
    [ObservableProperty]
    private bool _isReadOnly;

    /// <summary>Creates a document. It starts clean: the initial text is not an edit.</summary>
    /// <param name="untitledName">The name shown while the document has no file.</param>
    /// <param name="filePath">The file the text came from, or <see langword="null"/> for a new document.</param>
    /// <param name="text">The initial text.</param>
    /// <param name="encoding">The encoding to save with.</param>
    /// <param name="services">The services the document uses.</param>
    protected DocumentViewModel(string untitledName, string? filePath, string text, Encoding encoding, DocumentServices services)
    {
        _untitledName = untitledName;
        _filePath = filePath;
        _text = text;
        _services = services;
        Encoding = encoding;
        ScheduleCheck(TimeSpan.Zero);
    }

    /// <summary>Raised when something outside the editor (the error list) asks to show a position.</summary>
    public event EventHandler<NavigationRequestedEventArgs>? NavigationRequested;

    /// <summary>The file's last-write time when it was last read or written by the IDE; used to notice changes made elsewhere.</summary>
    public DateTime? DiskTimestampUtc { get; set; }

    /// <summary>Replaces the text with what is on disk now; the document is clean afterwards.</summary>
    /// <param name="text">The file's text.</param>
    public void Reload(string text)
    {
        Text = text;
        IsDirty = false;
    }

    /// <summary>The encoding the document is saved with; kept from the file it was opened from.</summary>
    public Encoding Encoding { get; }

    /// <summary>What kind of document this is.</summary>
    public abstract DocumentKind Kind { get; }

    /// <summary>The problems found by the last check: at most one for well-formedness, since a parser stops at the first.</summary>
    public ObservableCollection<DocumentDiagnostic> Diagnostics { get; } = new ObservableCollection<DocumentDiagnostic>();

    /// <summary>True for a document too long to check and fold live (see <see cref="LargeDocumentCharacters"/>).</summary>
    public bool IsLarge => Text.Length > LargeDocumentCharacters;

    /// <summary>The file name, or the untitled name while there is no file.</summary>
    public string Name => FilePath is null ? _untitledName : Path.GetFileName(FilePath);

    /// <summary>The tab title: the name, with an asterisk while there are unsaved changes.</summary>
    public string Title => IsDirty ? Name + "*" : Name;

    /// <summary>Records that the text now matches the file at <paramref name="path"/>.</summary>
    /// <param name="path">The file the text was saved to.</param>
    public void MarkSaved(string path)
    {
        FilePath = path;
        IsDirty = false;
    }

    /// <summary>
    /// Asks the editor to show a position (1-based line and column). When no editor is showing the document yet (its tab has just been
    /// selected), the request is kept for <see cref="TryTakePendingNavigation"/>.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <param name="takeFocus">Whether the editor takes the keyboard focus.</param>
    public void RequestNavigation(int line, int column, bool takeFocus = true)
    {
        EventHandler<NavigationRequestedEventArgs>? handler = NavigationRequested;
        if (handler is null)
        {
            _pendingNavigation = (line, column);
            return;
        }

        handler(this, new NavigationRequestedEventArgs(line, column, takeFocus));
    }
    /// <summary>Where the editor's caret is (1-based line and column); the tree follows it.</summary>
    public (int Line, int Column) CaretPosition { get; private set; } = (1, 1);

    /// <summary>Called by the editor when the caret moves.</summary>
    /// <param name="line">The 1-based line.</param>
    /// <param name="column">The 1-based column.</param>
    public void SetCaret(int line, int column)
    {
        if (CaretPosition != (line, column))
        {
            CaretPosition = (line, column);
            OnPropertyChanged(nameof(CaretPosition));
        }
    }


    /// <summary>Takes the position requested while no editor was showing this document, if any.</summary>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <returns><see langword="true"/> when there was a pending request.</returns>
    public bool TryTakePendingNavigation(out int line, out int column)
    {
        (line, column) = _pendingNavigation ?? (0, 0);
        bool pending = _pendingNavigation is not null;
        _pendingNavigation = null;
        return pending;
    }

    /// <summary>Changes part of the text, as one edit.</summary>
    /// <param name="edit">What to replace.</param>
    public void ApplyEdit(TextEdit edit) => Text = XmlTextEdits.Apply(Text, edit);

    /// <summary>Stops any check still waiting to run.</summary>
    public void Dispose()
    {
        _pendingCheck?.Dispose();
        _pendingCheck = null;
    }

    partial void OnTextChanged(string value)
    {
        IsDirty = true;
        OnPropertyChanged(nameof(IsLarge));
        ScheduleCheck(ValidationDelay);
    }

    partial void OnTextChanged(string? oldValue, string newValue) => TextEdited(oldValue ?? string.Empty, newValue);

    /// <summary>Called after the text changed, with the text before and after; lets a document keep things attached to lines in place.</summary>
    /// <param name="oldText">The text before.</param>
    /// <param name="newText">The text after.</param>
    protected virtual void TextEdited(string oldText, string newText)
    {
    }

    /// <summary>Schemas the user chose for this document; they replace the document's own <c>xsi:schemaLocation</c> hints. Empty when none.</summary>
    public System.Collections.Generic.IReadOnlyList<string> SchemaPaths { get; private set; } = Array.Empty<string>();

    /// <summary>Validates against <paramref name="paths"/> instead of the schemas the document names, and checks again now.</summary>
    /// <param name="paths">The XSD files.</param>
    public void AssignSchemas(System.Collections.Generic.IReadOnlyList<string> paths)
    {
        SchemaPaths = paths;
        OnPropertyChanged(nameof(SchemaPaths));
        ScheduleCheck(TimeSpan.Zero);
    }

    /// <summary>Goes back to the schemas the document names, and checks again now.</summary>
    public void ClearSchemas() => AssignSchemas(Array.Empty<string>());

    /// <summary>Checks the document now instead of waiting for a pause in typing.</summary>
    public void ValidateNow() => ScheduleCheck(TimeSpan.Zero);

    private sealed record CheckOutcome(System.Collections.Generic.IReadOnlyList<DocumentDiagnostic> Diagnostics, ValidationOutcome? Schema);

    // Each edit replaces the check that was waiting, so only a pause in typing causes a parse.
    private void ScheduleCheck(TimeSpan delay)
    {
        _pendingCheck?.Dispose();
        _pendingCheck = null;

        if (IsLarge)
        {
            Diagnostics.Clear();
            ValidationSummary = "Large file: live checking is off";
            return;
        }

        string snapshot = Text;
        SchemaSource schemaSource = new SchemaSource(FilePath, SchemaPaths);
        IXmlValidator? validator = Kind == DocumentKind.Xml ? _services.Validator : null;
        ValidationSummary = "Checking...";
        _pendingCheck = _services.Scheduler.Schedule(
            delay,
            token =>
            {
                System.Collections.Generic.IReadOnlyList<DocumentDiagnostic> wellFormed = _services.Checker.Check(snapshot, token);
                if (wellFormed.Count > 0 || validator is null)
                {
                    return new CheckOutcome(wellFormed, null);
                }

                ValidationOutcome schema = validator.Validate(snapshot, schemaSource, token);
                return new CheckOutcome(schema.Diagnostics, schema);
            },
            ApplyOutcome);
    }

    private void ApplyOutcome(CheckOutcome outcome)
    {
        Diagnostics.Clear();
        int errors = 0;
        foreach (DocumentDiagnostic diagnostic in outcome.Diagnostics)
        {
            Diagnostics.Add(diagnostic);
            if (diagnostic.Severity == DiagnosticSeverity.Error)
            {
                errors++;
            }
        }

        if (errors > 0)
        {
            ValidationSummary = errors.ToString(CultureInfo.InvariantCulture) + (errors == 1 ? " error" : " errors");
        }
        else if (outcome.Schema is null)
        {
            ValidationSummary = "Well-formed";
        }
        else if (!outcome.Schema.SchemaApplied)
        {
            ValidationSummary = "Well-formed (no schema)";
        }
        else
        {
            int warnings = outcome.Diagnostics.Count;
            ValidationSummary = "Valid against " + outcome.Schema.SchemaName
                + (warnings == 0 ? string.Empty : " (" + warnings.ToString(CultureInfo.InvariantCulture) + (warnings == 1 ? " warning)" : " warnings)"));
        }
    }

    /// <summary>Creates the document type that suits a file name: XSLT for <c>.xsl</c> and <c>.xslt</c>, XML otherwise.</summary>
    /// <param name="path">The file the text came from.</param>
    /// <param name="text">The text.</param>
    /// <param name="encoding">The file's encoding.</param>
    /// <param name="services">The services the document uses.</param>
    /// <returns>The new document.</returns>
    public static DocumentViewModel ForFile(string path, string text, Encoding encoding, DocumentServices services)
    {
        string extension = Path.GetExtension(path);
        bool xslt = extension.Equals(".xsl", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".xslt", StringComparison.OrdinalIgnoreCase);
        return xslt
            ? new XsltDocumentViewModel(string.Empty, path, text, encoding, services)
            : new XmlDocumentViewModel(string.Empty, path, text, encoding, services);
    }
}

/// <summary>A request to show a position in the editor.</summary>
internal sealed class NavigationRequestedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="line">The 1-based line.</param>
    /// <param name="column">The 1-based column.</param>
    /// <param name="takeFocus">Whether the editor takes the keyboard focus (false when the request comes from the tree, which keeps it).</param>
    public NavigationRequestedEventArgs(int line, int column, bool takeFocus = true)
    {
        Line = line;
        Column = column;
        TakeFocus = takeFocus;
    }

    /// <summary>The 1-based line.</summary>
    public int Line { get; }

    /// <summary>The 1-based column.</summary>
    public int Column { get; }

    /// <summary>Whether the editor takes the keyboard focus.</summary>
    public bool TakeFocus { get; }
}
