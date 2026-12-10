using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>
/// A transformation scenario: which open XML document is the source and which open stylesheet is applied, plus the last result.
/// The source and stylesheet follow the active tab until the user picks others.
/// </summary>
internal sealed partial class TransformViewModel : ObservableObject
{
    /// <summary>How long editing must pause before an automatic run.</summary>
    internal static readonly TimeSpan AutoRunDelay = TimeSpan.FromMilliseconds(800);

    private readonly ObservableCollection<DocumentViewModel> _documents;
    private readonly ITransformService _service;
    private readonly IWorkScheduler _scheduler;
    private IDisposable? _pendingAutoRun;
    private bool _changedDuringRun;
    private bool _profileThisRun;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private DocumentViewModel? _sourceDocument;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private DocumentViewModel? _stylesheetDocument;

    [ObservableProperty]
    private OutputViewModel? _selectedOutput;

    [ObservableProperty]
    private bool _autoRun;

    [ObservableProperty]
    private bool _profile;

    [ObservableProperty]
    private string _status = "Choose a source document and a stylesheet.";

    /// <summary>Creates the scenario over the open documents.</summary>
    /// <param name="documents">The open documents; the candidates follow it.</param>
    /// <param name="service">Runs the transformation.</param>
    /// <param name="scheduler">Delays automatic runs until typing pauses.</param>
    public TransformViewModel(ObservableCollection<DocumentViewModel> documents, ITransformService service, IWorkScheduler scheduler)
    {
        _documents = documents;
        _service = service;
        _scheduler = scheduler;
        documents.CollectionChanged += OnDocumentsChanged;
        RunCommand.CanExecuteChanged += (_, _) => RunProfiledCommand.NotifyCanExecuteChanged();
        Rebuild();
    }

    /// <summary>Raised after a run started with <see cref="RunProfiledCommand"/> produced a profile, so the window can show it.</summary>
    public event EventHandler? ProfileShown;

    /// <summary>The open XML documents.</summary>
    public ObservableCollection<DocumentViewModel> Sources { get; } = new ObservableCollection<DocumentViewModel>();

    /// <summary>The open stylesheets.</summary>
    public ObservableCollection<DocumentViewModel> Stylesheets { get; } = new ObservableCollection<DocumentViewModel>();

    /// <summary>The results of the last run: the principal result first, then any secondary documents.</summary>
    public ObservableCollection<OutputViewModel> Outputs { get; } = new ObservableCollection<OutputViewModel>();

    /// <summary>Where the time of the last profiled run went.</summary>
    public ProfileViewModel Profiling { get; } = new ProfileViewModel();

    /// <summary>Compile warnings, <c>xsl:message</c> output and errors from the last run.</summary>
    public ObservableCollection<TransformDiagnostic> Diagnostics { get; } = new ObservableCollection<TransformDiagnostic>();

    /// <summary>Makes the active tab the source (if it is XML) or the stylesheet (if it is XSLT), unless that tab is already chosen.</summary>
    /// <param name="active">The active document, or <see langword="null"/>.</param>
    public void FollowActiveDocument(DocumentViewModel? active)
    {
        if (active is null)
        {
            return;
        }

        if (active.Kind == DocumentKind.Xml)
        {
            SourceDocument = active;
        }
        else
        {
            StylesheetDocument = active;
        }
    }

    partial void OnSourceDocumentChanged(DocumentViewModel? oldValue, DocumentViewModel? newValue) => Watch(oldValue, newValue);

    partial void OnStylesheetDocumentChanged(DocumentViewModel? oldValue, DocumentViewModel? newValue) => Watch(oldValue, newValue);

    private bool CanRun() => SourceDocument is not null && StylesheetDocument is not null;

    private bool CanRunProfiled() => RunCommand.CanExecute(null);

    /// <summary>Runs once with profiling on, whatever <see cref="Profile"/> says, and leaves that option as it was.</summary>
    [RelayCommand(CanExecute = nameof(CanRunProfiled))]
    private void RunProfiled()
    {
        // The flag is set only when a run really starts, so it cannot leak into a later one.
        if (RunCommand.CanExecute(null))
        {
            _profileThisRun = true;
            RunCommand.Execute(null);
        }
    }

    // Runs on its own thread; the command is disabled while it runs, and RunCancelCommand stops it.
    [RelayCommand(CanExecute = nameof(CanRun), IncludeCancelCommand = true)]
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        DocumentViewModel? source = SourceDocument;
        DocumentViewModel? stylesheet = StylesheetDocument;
        if (source is null || stylesheet is null)
        {
            return;
        }

        bool oneOffProfile = _profileThisRun;
        _profileThisRun = false;
        _pendingAutoRun?.Dispose();
        _pendingAutoRun = null;
        _changedDuringRun = false;
        Status = "Running...";

        TransformResult result;
        try
        {
            result = await _service.RunAsync(
                new TransformRequest(source.Text, source.FilePath, stylesheet.Text, stylesheet.FilePath, Profile || oneOffProfile),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled";
            return;
        }

        Apply(result);
        if (oneOffProfile && result.Profile is not null)
        {
            ProfileShown?.Invoke(this, EventArgs.Empty);
        }

        if (AutoRun && _changedDuringRun)
        {
            ScheduleAutoRun();
        }
    }

    /// <summary>True when the user last chose to see HTML results as a rendered page; later results start that way. Remembered between runs of the IDE.</summary>
    [ObservableProperty]
    private bool _previewHtml;

    /// <summary>Whether a preview may read images, styles and fonts from the folders of the stylesheet and the source. On by default; remembered between runs of the IDE.</summary>
    [ObservableProperty]
    private bool _previewLocalFiles = true;

    private OutputViewModel NewOutput(string title, string text, string method)
    {
        OutputViewModel output = new OutputViewModel(
            title, text, method, PreviewHtml ? OutputViewMode.Preview : OutputViewMode.Source, PreviewFolders(), PreviewLocalFiles);
        output.ViewModeChosen += (_, mode) => PreviewHtml = mode == OutputViewMode.Preview;
        output.LocalFilesChosen += (_, allow) => PreviewLocalFiles = allow;
        return output;
    }

    // Relative addresses in a page are looked for beside the stylesheet first, then beside the source; a document without a file has no folder.
    private List<string> PreviewFolders()
    {
        List<string> folders = new List<string>();
        foreach (DocumentViewModel? document in new[] { StylesheetDocument, SourceDocument })
        {
            string? folder = document?.FilePath is null ? null : System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(document.FilePath));
            if (folder is not null && System.IO.Directory.Exists(folder) && !folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                folders.Add(folder);
            }
        }

        return folders;
    }

    internal void Apply(TransformResult result)
    {
        Diagnostics.Clear();
        foreach (TransformDiagnostic diagnostic in result.Diagnostics)
        {
            Diagnostics.Add(diagnostic);
        }

        Profiling.Show(result.Profile);
        Outputs.Clear();
        if (result.Cancelled)
        {
            Status = "Cancelled";
            return;
        }

        if (!result.Success)
        {
            int errors = result.Diagnostics.Count(d => d.Severity == TransformSeverity.Error);
            Status = "Failed: " + errors.ToString(CultureInfo.InvariantCulture) + (errors == 1 ? " error" : " errors");
            return;
        }

        Outputs.Add(NewOutput("Result", result.Output, result.Method));
        foreach (ResultDocument document in result.ResultDocuments)
        {
            Outputs.Add(NewOutput(document.Title, document.Text, document.Method));
        }

        SelectedOutput = Outputs[0];
        int messages = result.Diagnostics.Count;
        Status = "Transformed in " + ((long)result.Elapsed.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + " ms"
            + (messages == 0 ? string.Empty : ", " + messages.ToString(CultureInfo.InvariantCulture) + (messages == 1 ? " message" : " messages"));
        if (result.Profile is not null)
        {
            Status += "; profile on the Profile tab";
        }
    }

    // ── Keeping up with the open documents ────────────────────────────────────

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        Refill(Sources, _documents.Where(d => d.Kind == DocumentKind.Xml));
        Refill(Stylesheets, _documents.Where(d => d.Kind == DocumentKind.Xslt));

        // A document that was closed can no longer be chosen; a lone candidate is chosen for the user.
        if (SourceDocument is not null && !Sources.Contains(SourceDocument))
        {
            SourceDocument = null;
        }

        if (StylesheetDocument is not null && !Stylesheets.Contains(StylesheetDocument))
        {
            StylesheetDocument = null;
        }

        SourceDocument ??= Sources.Count == 1 ? Sources[0] : null;
        StylesheetDocument ??= Stylesheets.Count == 1 ? Stylesheets[0] : null;
    }

    private static void Refill(ObservableCollection<DocumentViewModel> target, IEnumerable<DocumentViewModel> items)
    {
        List<DocumentViewModel> wanted = items.ToList();
        if (target.SequenceEqual(wanted))
        {
            return;
        }

        target.Clear();
        foreach (DocumentViewModel item in wanted)
        {
            target.Add(item);
        }
    }

    // ── Automatic runs ────────────────────────────────────────────────────────

    private void Watch(DocumentViewModel? oldValue, DocumentViewModel? newValue)
    {
        if (oldValue is not null && !ReferenceEquals(oldValue, SourceDocument) && !ReferenceEquals(oldValue, StylesheetDocument))
        {
            oldValue.PropertyChanged -= OnWatchedDocumentChanged;
        }

        if (newValue is not null)
        {
            // Subscribing twice to the same document (it can be chosen as source and stylesheet) is harmless: -= then +=.
            newValue.PropertyChanged -= OnWatchedDocumentChanged;
            newValue.PropertyChanged += OnWatchedDocumentChanged;
        }
    }

    partial void OnAutoRunChanged(bool value)
    {
        if (value)
        {
            ScheduleAutoRun();
        }
        else
        {
            _pendingAutoRun?.Dispose();
            _pendingAutoRun = null;
        }
    }

    private void OnWatchedDocumentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DocumentViewModel.Text))
        {
            return;
        }

        if (RunCommand.IsRunning)
        {
            _changedDuringRun = true;
        }
        else if (AutoRun)
        {
            ScheduleAutoRun();
        }
    }

    // Each edit replaces the wait, so a run starts only after typing pauses.
    private void ScheduleAutoRun()
    {
        _pendingAutoRun?.Dispose();
        _pendingAutoRun = _scheduler.Schedule(AutoRunDelay, _ => 0, _ =>
        {
            _pendingAutoRun = null;
            if (CanRun() && !RunCommand.IsRunning)
            {
                RunCommand.Execute(null);
            }
        });
    }
}
