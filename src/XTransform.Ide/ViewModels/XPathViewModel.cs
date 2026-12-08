using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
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
/// The XPath pane: an expression, the namespace bindings, the open XML document it runs against, and the result sequence.
/// The source follows the active XML tab until another is picked.
/// </summary>
internal sealed partial class XPathViewModel : ObservableObject
{
    /// <summary>How long editing must pause before a live evaluation.</summary>
    internal static readonly TimeSpan LiveDelay = TimeSpan.FromMilliseconds(400);

    internal const int MaxHistory = 20;

    private readonly ObservableCollection<DocumentViewModel> _documents;
    private readonly IXPathService _service;
    private readonly IWorkScheduler _scheduler;
    private IDisposable? _pendingLive;
    private bool _changedDuringRun;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private DocumentViewModel? _sourceDocument;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private string _expression = string.Empty;

    [ObservableProperty]
    private bool _liveEvaluate;

    [ObservableProperty]
    private XPathItem? _selectedResult;

    [ObservableProperty]
    private string _status = "Enter an expression.";

    [ObservableProperty]
    private XPathError? _error;

    /// <summary>Creates the pane over the open documents.</summary>
    /// <param name="documents">The open documents.</param>
    /// <param name="service">Evaluates expressions.</param>
    /// <param name="scheduler">Delays live evaluation until typing pauses.</param>
    public XPathViewModel(ObservableCollection<DocumentViewModel> documents, IXPathService service, IWorkScheduler scheduler)
    {
        _documents = documents;
        _service = service;
        _scheduler = scheduler;
        documents.CollectionChanged += OnDocumentsChanged;
        Namespaces.CollectionChanged += OnNamespacesChanged;
        Rebuild();
    }

    /// <summary>The open XML documents.</summary>
    public ObservableCollection<DocumentViewModel> Sources { get; } = new ObservableCollection<DocumentViewModel>();

    /// <summary>The namespace bindings of the static context.</summary>
    public ObservableCollection<NamespaceRowViewModel> Namespaces { get; } = new ObservableCollection<NamespaceRowViewModel>();

    /// <summary>The result sequence of the last evaluation.</summary>
    public ObservableCollection<XPathItem> Results { get; } = new ObservableCollection<XPathItem>();

    /// <summary>Expressions that evaluated successfully, most recent first.</summary>
    public ObservableCollection<string> History { get; } = new ObservableCollection<string>();

    /// <summary>The text to show for the selected result: the serialized node, or the value of an atomic item.</summary>
    public string SelectedDetail => SelectedResult is null ? string.Empty : SelectedResult.Xml ?? SelectedResult.Value;

    /// <summary>Makes the active tab the source when it is XML.</summary>
    /// <param name="active">The active document, or <see langword="null"/>.</param>
    public void FollowActiveDocument(DocumentViewModel? active)
    {
        if (active is { Kind: DocumentKind.Xml })
        {
            SourceDocument = active;
        }
    }

    /// <summary>Replaces the bindings with the namespace declarations on the source's root element.</summary>
    [RelayCommand]
    private void RefreshNamespaces()
    {
        Namespaces.Clear();
        if (SourceDocument is null)
        {
            return;
        }

        foreach (NamespaceBinding binding in _service.ReadRootNamespaces(SourceDocument.Text))
        {
            Namespaces.Add(new NamespaceRowViewModel(binding.Prefix, binding.Uri));
        }
    }

    /// <summary>Puts a history entry back in the expression box.</summary>
    /// <param name="entry">The expression.</param>
    [RelayCommand]
    private void UseHistory(string? entry)
    {
        if (!string.IsNullOrEmpty(entry))
        {
            Expression = entry;
        }
    }

    partial void OnSourceDocumentChanged(DocumentViewModel? oldValue, DocumentViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnSourceChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnSourceChanged;
        }

        RefreshNamespaces();
        ScheduleLive();
    }

    partial void OnExpressionChanged(string value) => ScheduleLive();

    partial void OnSelectedResultChanged(XPathItem? value) => OnPropertyChanged(nameof(SelectedDetail));

    partial void OnLiveEvaluateChanged(bool value)
    {
        if (value)
        {
            ScheduleLive();
        }
        else
        {
            CancelLive();
        }
    }

    private bool CanRun() => SourceDocument is not null && !string.IsNullOrWhiteSpace(Expression);

    [RelayCommand(CanExecute = nameof(CanRun), IncludeCancelCommand = true)]
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        DocumentViewModel? source = SourceDocument;
        if (source is null || string.IsNullOrWhiteSpace(Expression))
        {
            return;
        }

        CancelLive();
        _changedDuringRun = false;
        string expression = Expression;
        Status = "Running...";

        XPathQueryResult result;
        try
        {
            result = await _service.EvaluateAsync(
                new XPathRequest(source.Text, source.FilePath, expression, Namespaces.Select(n => new NamespaceBinding(n.Prefix.Trim(), n.Uri.Trim())).ToList()),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled";
            return;
        }

        Apply(expression, result);
        if (LiveEvaluate && _changedDuringRun)
        {
            ScheduleLive();
        }
    }

    private void Apply(string expression, XPathQueryResult result)
    {
        Results.Clear();
        SelectedResult = null;
        Error = result.Error;
        if (result.Cancelled)
        {
            Status = "Cancelled";
            return;
        }

        if (result.Error is { } error)
        {
            Status = (error.Code.Length == 0 ? string.Empty : error.Code + ": ") + error.Text
                + (error.IsStatic && error.Start >= 0 ? " (at position " + (error.Start + 1).ToString(CultureInfo.InvariantCulture) + ")" : string.Empty);
            return;
        }

        foreach (XPathItem item in result.Items)
        {
            Results.Add(item);
        }

        Status = result.Items.Count.ToString(CultureInfo.InvariantCulture) + (result.Items.Count == 1 ? " item" : " items")
            + " in " + ((long)result.Elapsed.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + " ms";
        Remember(expression);
    }

    private void Remember(string expression)
    {
        History.Remove(expression);
        History.Insert(0, expression);
        while (History.Count > MaxHistory)
        {
            History.RemoveAt(History.Count - 1);
        }
    }

    // ── Keeping up with the open documents ────────────────────────────────────

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        Sources.Clear();
        foreach (DocumentViewModel document in _documents.Where(d => d.Kind == DocumentKind.Xml))
        {
            Sources.Add(document);
        }

        if (SourceDocument is not null && !Sources.Contains(SourceDocument))
        {
            SourceDocument = null;
        }

        SourceDocument ??= Sources.Count == 1 ? Sources[0] : null;
    }

    // ── Live evaluation ───────────────────────────────────────────────────────

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.Text))
        {
            ScheduleLive();
        }
    }

    private void OnNamespacesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (NamespaceRowViewModel row in e.NewItems)
            {
                row.PropertyChanged += (_, _) => ScheduleLive();
            }
        }
    }

    private void CancelLive()
    {
        _pendingLive?.Dispose();
        _pendingLive = null;
    }

    // Each change replaces the wait, so an evaluation starts only after typing pauses.
    private void ScheduleLive()
    {
        if (!LiveEvaluate)
        {
            return;
        }

        if (RunCommand.IsRunning)
        {
            _changedDuringRun = true;
            return;
        }

        CancelLive();
        _pendingLive = _scheduler.Schedule(LiveDelay, _ => 0, _ =>
        {
            _pendingLive = null;
            if (CanRun() && !RunCommand.IsRunning)
            {
                RunCommand.Execute(null);
            }
        });
    }
}
