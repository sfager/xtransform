using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>The view model of the main window: the open documents and the commands that open, save and close them.</summary>
internal sealed partial class MainViewModel : ObservableObject
{
    private const int MaxRecentFiles = 10;
    private const int MaxSchemaAssignments = 100;
    private const int MaxBreakpointSets = 100;

    private const string XmlTemplate = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<root>\r\n</root>";

    private const string XsltTemplate =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" +
        "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">\r\n" +
        "  <xsl:output method=\"xml\" indent=\"yes\"/>\r\n" +
        "\r\n" +
        "  <xsl:template match=\"/\">\r\n" +
        "  </xsl:template>\r\n" +
        "</xsl:stylesheet>";

    private readonly IFileService _files;
    private readonly IFileDialogService _dialogs;
    private readonly IMessageService _messages;
    private readonly DocumentServices _services;
    private readonly ITransformService _transformService;
    private int _untitledCount;
    private readonly System.Collections.Generic.List<SchemaAssignment> _schemaAssignments = new System.Collections.Generic.List<SchemaAssignment>();
    private readonly System.Collections.Generic.List<BreakpointSet> _breakpointSets = new System.Collections.Generic.List<BreakpointSet>();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveAsCommand))]
    [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrettyPrintCommand))]
    [NotifyCanExecuteChangedFor(nameof(AssignSchemaCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearSchemaCommand))]
    [NotifyCanExecuteChangedFor(nameof(ValidateCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleGridCommand))]
    [NotifyPropertyChangedFor(nameof(Title))]
    private DocumentViewModel? _activeDocument;

    [ObservableProperty]
    private string _status = "Ready";

    /// <summary>Creates the main view model.</summary>
    /// <param name="files">Reads and writes files.</param>
    /// <param name="dialogs">Asks the user for file names.</param>
    /// <param name="messages">Asks and tells the user things.</param>
    /// <param name="services">The services each document uses.</param>
    /// <param name="transformService">Runs transformations.</param>
    /// <param name="xpathService">Evaluates XPath expressions.</param>
    public MainViewModel(IFileService files, IFileDialogService dialogs, IMessageService messages, DocumentServices services, ITransformService transformService, IXPathService xpathService)
    {
        _files = files;
        _dialogs = dialogs;
        _messages = messages;
        _services = services;
        _transformService = transformService;
        Transform = new TransformViewModel(Documents, transformService, services.Scheduler);
        Debug = new DebugViewModel(Transform, transformService, Documents, FindOpenModule, document => ActiveDocument = document);
        XPath = new XPathViewModel(Documents, xpathService, services.Scheduler);
        Tree = new XmlTreeViewModel(services.Scheduler);
        Documents.CollectionChanged += OnDocumentsChangedForBreakpoints;
    }

    /// <summary>Raised when the user asks to exit and every document has been dealt with.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>The transformation scenario: source, stylesheet and the last result.</summary>
    public TransformViewModel Transform { get; }

    /// <summary>Breakpoints, stepping and the paused state of the stylesheet.</summary>
    public DebugViewModel Debug { get; }

    /// <summary>The XPath query pane.</summary>
    public XPathViewModel XPath { get; }

    /// <summary>The XML tree of the active document.</summary>
    public XmlTreeViewModel Tree { get; }

    /// <summary>The open documents, in tab order.</summary>
    public ObservableCollection<DocumentViewModel> Documents { get; } = new ObservableCollection<DocumentViewModel>();

    /// <summary>Recently opened or saved files, most recent first.</summary>
    public ObservableCollection<string> RecentFiles { get; } = new ObservableCollection<string>();

    /// <summary>The window title: the active document's name and the application name.</summary>
    public string Title => ActiveDocument is null ? "XTransform IDE" : ActiveDocument.Title + " - XTransform IDE";

    /// <summary>Asks about every document with unsaved changes, in tab order.</summary>
    /// <returns><see langword="true"/> when all are saved or discarded; <see langword="false"/> when the user cancelled or a save failed.</returns>
    public bool TryCloseAll()
    {
        foreach (DocumentViewModel document in Documents.ToArray())
        {
            if (!TryClose(document))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Closes a document, first offering to save unsaved changes.</summary>
    /// <param name="document">The document to close.</param>
    /// <returns><see langword="false"/> when the user cancelled or the save failed, so the document stays open.</returns>
    public bool TryClose(DocumentViewModel document)
    {
        if (document.IsDirty)
        {
            switch (_messages.ConfirmSave(document.Name))
            {
                case SaveChoice.Cancel:
                    return false;
                case SaveChoice.Save:
                    if (!Save(document))
                    {
                        return false;
                    }

                    break;
            }
        }

        int index = Documents.IndexOf(document);
        Documents.Remove(document);
        document.Dispose();
        if (ReferenceEquals(ActiveDocument, document))
        {
            ActiveDocument = Documents.Count == 0 ? null : Documents[Math.Min(index, Documents.Count - 1)];
        }

        return true;
    }

    [RelayCommand]
    private void NewXml() => AddUntitled(untitled => new XmlDocumentViewModel(untitled, null, XmlTemplate, new UTF8Encoding(false), _services));

    [RelayCommand]
    private void NewXslt() => AddUntitled(untitled => new XsltDocumentViewModel(untitled, null, XsltTemplate, new UTF8Encoding(false), _services));

    [RelayCommand]
    private void Open()
    {
        string? path = _dialogs.PickOpenFile();
        if (path is not null)
        {
            OpenFile(path);
        }
    }

    [RelayCommand]
    private void OpenRecent(string? path)
    {
        if (path is not null)
        {
            OpenFile(path);
        }
    }

    [RelayCommand(CanExecute = nameof(HasActiveDocument))]
    private void Save()
    {
        if (ActiveDocument is not null)
        {
            Save(ActiveDocument);
        }
    }

    [RelayCommand(CanExecute = nameof(HasActiveDocument))]
    private void SaveAs()
    {
        if (ActiveDocument is not null)
        {
            SaveAs(ActiveDocument);
        }
    }

    // The tab's close button passes its document; the keyboard shortcut passes nothing and means the active one.
    [RelayCommand(CanExecute = nameof(HasActiveDocument))]
    private void Close(DocumentViewModel? document)
    {
        DocumentViewModel? target = document ?? ActiveDocument;
        if (target is not null)
        {
            TryClose(target);
        }
    }

    [RelayCommand]
    private void Exit()
    {
        if (TryCloseAll())
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    [ObservableProperty]
    private bool _wordWrap;

    // Pretty-printing replaces the whole text; the editor applies the replacement as one undoable change.
    [RelayCommand(CanExecute = nameof(HasActiveDocument))]
    private void PrettyPrint()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        try
        {
            ActiveDocument.Text = XmlFormatter.Format(ActiveDocument.Text);
            Status = "Formatted " + ActiveDocument.Name;
        }
        catch (System.Xml.XmlException ex)
        {
            _messages.ShowError("Cannot format", "The document is not well-formed XML." + Environment.NewLine + Environment.NewLine + ex.Message);
        }
    }

    private bool IsXmlActive() => ActiveDocument?.Kind == DocumentKind.Xml;

    // Schemas apply to XML documents only; a stylesheet is not validated against an XSD.
    [RelayCommand(CanExecute = nameof(IsXmlActive))]
    private void AssignSchema()
    {
        string? path = _dialogs.PickSchemaFile();
        if (path is not null && ActiveDocument is not null)
        {
            ActiveDocument.AssignSchemas(new[] { path });
            RememberSchemas(ActiveDocument);
            Status = "Validating " + ActiveDocument.Name + " against " + System.IO.Path.GetFileName(path);
        }
    }

    [RelayCommand(CanExecute = nameof(IsXmlActive))]
    private void ClearSchema()
    {
        if (ActiveDocument is not null)
        {
            ActiveDocument.ClearSchemas();
            RememberSchemas(ActiveDocument);
        }
    }

    // Switches the active XML document between its text and its table.
    [RelayCommand(CanExecute = nameof(IsXmlActive))]
    private void ToggleGrid()
    {
        if (ActiveDocument is XmlDocumentViewModel xml)
        {
            xml.ViewMode = xml.ViewMode == DocumentViewMode.Grid ? DocumentViewMode.Text : DocumentViewMode.Grid;
        }
    }

    [RelayCommand(CanExecute = nameof(IsXmlActive))]
    private void Validate()
    {
        ActiveDocument?.ValidateNow();
    }

    // The error list passes the diagnostic the user chose; the editor of the active document scrolls to it.
    [RelayCommand]
    private void GoToDiagnostic(DocumentDiagnostic? diagnostic)
    {
        if (diagnostic is not null && ActiveDocument is not null && diagnostic.Line > 0)
        {
            ActiveDocument.RequestNavigation(diagnostic.Line, Math.Max(diagnostic.Column, 1));
        }
    }

    partial void OnActiveDocumentChanged(DocumentViewModel? value)
    {
        Transform.FollowActiveDocument(value);
        XPath.FollowActiveDocument(value);
        Tree.SetDocument(value);
    }

    // Puts the node's path in the XPath pane and runs it there.
    [RelayCommand]
    private void SendToXPath(XmlNodeViewModel? node)
    {
        if (node is null || node.Node is null)
        {
            return;
        }

        if (ActiveDocument is { Kind: DocumentKind.Xml } source)
        {
            XPath.SourceDocument = source;
        }

        XPath.Expression = node.XPath;
        if (XPath.RunCommand.CanExecute(null))
        {
            XPath.RunCommand.Execute(null);
        }
    }

    // Shows a result node in the source: activates the source tab and puts the caret at the node.
    [RelayCommand]
    private void GoToXPathResult(XPathItem? item)
    {
        if (item is null || item.Line <= 0 || XPath.SourceDocument is not { } source)
        {
            return;
        }

        ActiveDocument = source;
        source.RequestNavigation(item.Line, Math.Max(item.Column, 1));
    }

    [RelayCommand]
    private void OpenOutputInNewTab(OutputViewModel? output)
    {
        if (output is not null)
        {
            AddUntitled(untitled => new XmlDocumentViewModel(untitled, null, output.Text, new UTF8Encoding(false), _services));
        }
    }

    [RelayCommand]
    private void SaveOutputAs(OutputViewModel? output)
    {
        if (output is null)
        {
            return;
        }

        string baseName = Transform.SourceDocument is null ? "result" : Path.GetFileNameWithoutExtension(Transform.SourceDocument.Name) + "-result";
        string? path = _dialogs.PickSaveFile(baseName + output.Extension);
        if (path is null)
        {
            return;
        }

        try
        {
            _files.Write(Path.GetFullPath(path), output.Text, new UTF8Encoding(false));
            Status = "Saved " + path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _messages.ShowError("Cannot save file", path + Environment.NewLine + Environment.NewLine + ex.Message);
        }
    }

    // A diagnostic's position is in the source, the stylesheet, or a module the stylesheet includes; show it in whichever is open.
    [RelayCommand]
    private void GoToTransformDiagnostic(TransformDiagnostic? diagnostic)
    {
        if (diagnostic is null || diagnostic.Line <= 0)
        {
            return;
        }

        DocumentViewModel? target = diagnostic.Origin == TransformOrigin.Source
            ? Transform.SourceDocument
            : diagnostic.ModuleUri is null ? Transform.StylesheetDocument : FindOpenModule(diagnostic.ModuleUri);
        if (target is null)
        {
            return;
        }

        ActiveDocument = target;
        target.RequestNavigation(diagnostic.Line, Math.Max(diagnostic.Column, 1));
    }

    // A template or function in the profile: show its declaration in the stylesheet (or the module it is in).
    [RelayCommand]
    private void GoToProfileEntry(ProfileRowViewModel? row)
    {
        if (row is null || row.Entry.Line <= 0)
        {
            return;
        }

        DocumentViewModel? target = row.Entry.ModuleUri is null ? Transform.StylesheetDocument : FindOpenModule(row.Entry.ModuleUri);
        if (target is null)
        {
            return;
        }

        ActiveDocument = target;
        target.RequestNavigation(row.Entry.Line, Math.Max(row.Entry.Column, 1));
    }

    // Sets or clears a breakpoint on the caret's line of the active stylesheet.
    [RelayCommand]
    private void ToggleBreakpoint()
    {
        if (ActiveDocument is XsltDocumentViewModel stylesheet)
        {
            stylesheet.ToggleBreakpoint(stylesheet.CaretPosition.Line);
        }
    }

    // A frame of the call stack: show the place its template has reached.
    [RelayCommand]
    private void GoToDebugFrame(DebugFrame? frame)
    {
        if (frame is null || frame.Line <= 0)
        {
            return;
        }

        DocumentViewModel? target = frame.ModuleUri is null ? Transform.StylesheetDocument : FindOpenModule(frame.ModuleUri);
        if (target is null)
        {
            return;
        }

        ActiveDocument = target;
        target.RequestNavigation(frame.Line, Math.Max(frame.Column, 1));
    }

    private DocumentViewModel? FindOpenModule(string moduleUri)
    {
        string path = Uri.TryCreate(moduleUri, UriKind.Absolute, out Uri? uri) && uri.IsFile ? uri.LocalPath : moduleUri;
        return Documents.FirstOrDefault(d => d.FilePath is not null
            && string.Equals(Path.GetFullPath(d.FilePath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
    }

    // ── Settings, command-line and drag-and-drop ──────────────────────────────

    /// <summary>Restores what was remembered: recent files (those that still exist), word wrap and the XPath history.</summary>
    /// <param name="settings">The settings.</param>
    public void ApplySettings(AppSettings settings)
    {
        WordWrap = settings.WordWrap;
        Transform.PreviewHtml = settings.PreviewHtml;
        Transform.PreviewLocalFiles = settings.PreviewLocalFiles;
        RecentFiles.Clear();
        foreach (string path in settings.RecentFiles.Where(p => _files.GetLastWriteTimeUtc(p) is not null).Take(MaxRecentFiles))
        {
            RecentFiles.Add(path);
        }

        _schemaAssignments.Clear();
        foreach (SchemaAssignment assignment in settings.SchemaAssignments.Where(a => _files.GetLastWriteTimeUtc(a.Document) is not null).TakeLast(MaxSchemaAssignments))
        {
            _schemaAssignments.Add(new SchemaAssignment { Document = assignment.Document, Schemas = assignment.Schemas.ToList() });
        }

        _breakpointSets.Clear();
        foreach (BreakpointSet set in settings.BreakpointSets.Where(b => _files.GetLastWriteTimeUtc(b.Document) is not null).TakeLast(MaxBreakpointSets))
        {
            _breakpointSets.Add(new BreakpointSet { Document = set.Document, Lines = set.Lines.ToList(), Conditions = new System.Collections.Generic.Dictionary<int, string>(set.Conditions), TextHash = set.TextHash });
        }

        XPath.History.Clear();
        foreach (string expression in settings.XPathHistory.Take(XPathViewModel.MaxHistory))
        {
            XPath.History.Add(expression);
        }
    }

    /// <summary>Collects what is worth remembering. The window's place is added by the view.</summary>
    /// <returns>The settings.</returns>
    public AppSettings CaptureSettings() => new AppSettings
    {
        WordWrap = WordWrap,
        PreviewHtml = Transform.PreviewHtml,
        PreviewLocalFiles = Transform.PreviewLocalFiles,
        RecentFiles = RecentFiles.ToList(),
        XPathHistory = XPath.History.ToList(),
        SchemaAssignments = _schemaAssignments.Select(a => new SchemaAssignment { Document = a.Document, Schemas = a.Schemas.ToList() }).ToList(),
        BreakpointSets = _breakpointSets.Select(b => new BreakpointSet { Document = b.Document, Lines = b.Lines.ToList(), Conditions = new System.Collections.Generic.Dictionary<int, string>(b.Conditions), TextHash = b.TextHash }).ToList(),
    };

    /// <summary>Opens each path (command-line arguments, files dropped on the window). Paths that are not files are reported.</summary>
    /// <param name="paths">The paths.</param>
    public void OpenFiles(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                OpenFile(path);
            }
        }
    }

    // ── Changes made outside the IDE ──────────────────────────────────────────

    private bool _checkingDisk;

    /// <summary>
    /// Looks for open files that changed or vanished on disk since the IDE last read or wrote them, and asks what to do. Called when the window is
    /// activated. Each change is asked about once. A file the user keeps as is, or that was deleted, is marked as having unsaved changes.
    /// </summary>
    public void CheckExternalChanges()
    {
        if (_checkingDisk)
        {
            return;
        }

        // Showing a prompt deactivates and then reactivates the window; without this the check would re-enter itself.
        _checkingDisk = true;
        try
        {
            foreach (DocumentViewModel document in Documents.ToList())
            {
                if (document.FilePath is null)
                {
                    continue;
                }

                DateTime? now = _files.GetLastWriteTimeUtc(document.FilePath);
                if (now == document.DiskTimestampUtc)
                {
                    continue;
                }

                document.DiskTimestampUtc = now;
                if (now is null)
                {
                    document.IsDirty = true;
                    Status = document.FilePath + " no longer exists on disk";
                    continue;
                }

                ReloadOrKeep(document);
            }
        }
        finally
        {
            _checkingDisk = false;
        }
    }

    private void ReloadOrKeep(DocumentViewModel document)
    {
        string path = document.FilePath!;
        string question = path + Environment.NewLine + Environment.NewLine + "This file was changed outside the IDE. Reload it?"
            + (document.IsDirty ? Environment.NewLine + "Your unsaved changes in the editor will be lost." : string.Empty);
        if (!_messages.Confirm("File changed", question))
        {
            // Keeping the editor's text means it now differs from the disk; saving will overwrite the disk.
            document.IsDirty = true;
            return;
        }

        try
        {
            document.Reload(_files.Read(path).Text);
            RememberBreakpoints(document);
            Status = "Reloaded " + path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _messages.ShowError("Cannot reload file", path + Environment.NewLine + Environment.NewLine + ex.Message);
        }
    }

    // ── Moving between documents ──────────────────────────────────────────────

    [RelayCommand]
    private void NextDocument() => Step(1);

    [RelayCommand]
    private void PreviousDocument() => Step(-1);

    private void Step(int direction)
    {
        if (Documents.Count < 2 || ActiveDocument is null)
        {
            return;
        }

        int index = (Documents.IndexOf(ActiveDocument) + direction + Documents.Count) % Documents.Count;
        ActiveDocument = Documents[index];
    }

    private bool HasActiveDocument() => ActiveDocument is not null;

    private void AddUntitled(Func<string, DocumentViewModel> create)
    {
        _untitledCount++;
        DocumentViewModel document = create("Untitled " + _untitledCount.ToString(CultureInfo.InvariantCulture));
        Documents.Add(document);
        ActiveDocument = document;
    }

    private void OpenFile(string path)
    {
        string fullPath = Path.GetFullPath(path);
        DocumentViewModel? existing = Documents.FirstOrDefault(
            d => d.FilePath is not null && string.Equals(d.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            ActiveDocument = existing;
            return;
        }

        FileContent content;
        try
        {
            content = _files.Read(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _messages.ShowError("Cannot open file", fullPath + Environment.NewLine + Environment.NewLine + ex.Message);
            return;
        }

        DocumentViewModel document = DocumentViewModel.ForFile(fullPath, content.Text, content.Encoding, _services);
        document.DiskTimestampUtc = _files.GetLastWriteTimeUtc(fullPath);
        SchemaAssignment? remembered = _schemaAssignments.Find(a => string.Equals(a.Document, fullPath, StringComparison.OrdinalIgnoreCase));
        if (remembered is not null)
        {
            document.AssignSchemas(remembered.Schemas.ToList());
        }

        if (document is XsltDocumentViewModel stylesheet)
        {
            BreakpointSet? breakpoints = _breakpointSets.Find(b => string.Equals(b.Document, fullPath, StringComparison.OrdinalIgnoreCase));
            if (breakpoints is not null && string.Equals(breakpoints.TextHash, HashOf(stylesheet.Text), StringComparison.Ordinal))
            {
                stylesheet.RestoreBreakpoints(breakpoints.Lines, breakpoints.Conditions);
            }
        }

        Documents.Add(document);
        ActiveDocument = document;
        RememberRecent(fullPath);
        Status = "Opened " + fullPath;
    }

    // Keeps the document's chosen schemas against its file so they come back when it is opened again; a document without a file cannot be remembered.
    private void RememberSchemas(DocumentViewModel document)
    {
        if (document.FilePath is null)
        {
            return;
        }

        _schemaAssignments.RemoveAll(a => string.Equals(a.Document, document.FilePath, StringComparison.OrdinalIgnoreCase));
        if (document.SchemaPaths.Count > 0)
        {
            _schemaAssignments.Add(new SchemaAssignment { Document = document.FilePath, Schemas = document.SchemaPaths.ToList() });
            if (_schemaAssignments.Count > MaxSchemaAssignments)
            {
                _schemaAssignments.RemoveAt(0);
            }
        }
    }

    // Breakpoints are line numbers, so they are remembered with a hash of the text they were set in and come back only for that text.
    // A document with unsaved changes waits until it is saved: its file does not hold the text the lines belong to.
    private void RememberBreakpoints(DocumentViewModel document)
    {
        if (document is not XsltDocumentViewModel stylesheet || stylesheet.FilePath is null || stylesheet.IsDirty)
        {
            return;
        }

        _breakpointSets.RemoveAll(b => string.Equals(b.Document, stylesheet.FilePath, StringComparison.OrdinalIgnoreCase));
        if (stylesheet.Breakpoints.Count > 0)
        {
            _breakpointSets.Add(new BreakpointSet { Document = stylesheet.FilePath, Lines = stylesheet.BreakpointLines(), Conditions = ConditionsOf(stylesheet), TextHash = HashOf(stylesheet.Text) });
            if (_breakpointSets.Count > MaxBreakpointSets)
            {
                _breakpointSets.RemoveAt(0);
            }
        }
    }

    private static Dictionary<int, string> ConditionsOf(XsltDocumentViewModel stylesheet)
    {
        Dictionary<int, string> conditions = new Dictionary<int, string>();
        foreach (KeyValuePair<int, string?> breakpoint in stylesheet.BreakpointConditions())
        {
            if (breakpoint.Value is not null)
            {
                conditions[breakpoint.Key] = breakpoint.Value;
            }
        }

        return conditions;
    }

    private static string HashOf(string text)
    {
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private void OnDocumentsChangedForBreakpoints(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (XsltDocumentViewModel old in e.OldItems.OfType<XsltDocumentViewModel>())
            {
                old.BreakpointsChanged -= OnBreakpointsChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (XsltDocumentViewModel added in e.NewItems.OfType<XsltDocumentViewModel>())
            {
                added.BreakpointsChanged += OnBreakpointsChanged;
            }
        }
    }

    private void OnBreakpointsChanged(object? sender, EventArgs e)
    {
        if (sender is DocumentViewModel document)
        {
            RememberBreakpoints(document);
        }
    }

    private bool Save(DocumentViewModel document) =>
        document.FilePath is null ? SaveAs(document) : WriteTo(document, document.FilePath);

    private bool SaveAs(DocumentViewModel document)
    {
        string? path = _dialogs.PickSaveFile(document.Name);
        return path is not null && WriteTo(document, Path.GetFullPath(path));
    }

    private bool WriteTo(DocumentViewModel document, string path)
    {
        try
        {
            _files.Write(path, document.Text, document.Encoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _messages.ShowError("Cannot save file", path + Environment.NewLine + Environment.NewLine + ex.Message);
            return false;
        }

        document.MarkSaved(path);
        RememberSchemas(document);
        RememberBreakpoints(document);
        document.DiskTimestampUtc = _files.GetLastWriteTimeUtc(path);
        OnPropertyChanged(nameof(Title));
        RememberRecent(path);
        Status = "Saved " + path;
        return true;
    }

    private void RememberRecent(string path)
    {
        string? existing = RecentFiles.FirstOrDefault(r => string.Equals(r, path, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            RecentFiles.Remove(existing);
        }

        RecentFiles.Insert(0, path);
        while (RecentFiles.Count > MaxRecentFiles)
        {
            RecentFiles.RemoveAt(RecentFiles.Count - 1);
        }
    }
}
