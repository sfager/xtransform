using System;
using System.Collections.Generic;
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

/// <summary>Whether a debugging session is going and what it is doing.</summary>
internal enum DebugState
{
    /// <summary>No session.</summary>
    Idle,

    /// <summary>The run is going, until a breakpoint or the end.</summary>
    Running,

    /// <summary>The run is waiting for the user at an instruction.</summary>
    Paused,
}

/// <summary>
/// Debugging the chosen source with the chosen stylesheet: breakpoints and stepping, the call stack and the variables at a pause. A
/// session ends with the run, and its result is shown like that of a normal run.
/// </summary>
internal sealed partial class DebugViewModel : ObservableObject
{
    private readonly TransformViewModel _transform;
    private readonly ITransformService _service;
    private readonly ObservableCollection<DocumentViewModel> _documents;
    private readonly Func<string, DocumentViewModel?> _findModule;
    private readonly Action<DocumentViewModel> _activate;
    private DebugSession? _session;
    private Action? _cancelRun;
    private XsltDocumentViewModel? _marked;
    private int _pauseId;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartOrContinueCommand))]
    [NotifyCanExecuteChangedFor(nameof(StepIntoCommand))]
    [NotifyCanExecuteChangedFor(nameof(StepOverCommand))]
    [NotifyCanExecuteChangedFor(nameof(StepOutCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private DebugState _state;

    [ObservableProperty]
    private string _status = "Not debugging. Set breakpoints in the stylesheet (F9), then Debug > Start.";

    [ObservableProperty]
    private string? _context;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddWatchCommand))]
    private string _newWatch = string.Empty;

    /// <summary>Creates the debugger for a scenario.</summary>
    /// <param name="transform">The scenario: which source and stylesheet, and where results go.</param>
    /// <param name="service">Runs the transformation.</param>
    /// <param name="documents">The open documents.</param>
    /// <param name="findModule">Finds the open document for a stylesheet module URI.</param>
    /// <param name="activate">Shows a document.</param>
    public DebugViewModel(
        TransformViewModel transform,
        ITransformService service,
        ObservableCollection<DocumentViewModel> documents,
        Func<string, DocumentViewModel?> findModule,
        Action<DocumentViewModel> activate)
    {
        _transform = transform;
        _service = service;
        _documents = documents;
        _findModule = findModule;
        _activate = activate;
        transform.PropertyChanged += OnTransformChanged;

        // Starting depends on whether an ordinary run is going; that is not a property of the scenario, so listen to the run command.
        transform.RunCommand.CanExecuteChanged += (_, _) => RefreshStartCommands();
        documents.CollectionChanged += OnDocumentsChanged;
        foreach (XsltDocumentViewModel document in documents.OfType<XsltDocumentViewModel>())
        {
            document.BreakpointsChanged += OnBreakpointsChanged;
        }

        RebuildBreakpointRows();
    }

    /// <summary>Raised on the UI thread when a run pauses, so the window can show the Debug tab.</summary>
    public event EventHandler? PauseReached;

    /// <summary>The call stack at the pause, outermost first.</summary>
    public ObservableCollection<DebugFrame> CallStack { get; } = new ObservableCollection<DebugFrame>();

    /// <summary>The variables at the pause, innermost first.</summary>
    public ObservableCollection<DebugVariable> Variables { get; } = new ObservableCollection<DebugVariable>();

    /// <summary>Every breakpoint of every open stylesheet, with its condition.</summary>
    public ObservableCollection<BreakpointRowViewModel> Breakpoints { get; } = new ObservableCollection<BreakpointRowViewModel>();

    /// <summary>The expressions evaluated at every pause; they last as long as the IDE does.</summary>
    public ObservableCollection<WatchViewModel> Watches { get; } = new ObservableCollection<WatchViewModel>();

    /// <summary>Shows a breakpoint's line in its stylesheet.</summary>
    /// <param name="row">The breakpoint.</param>
    public void GoTo(BreakpointRowViewModel row)
    {
        _activate(row.Document);
        row.Document.RequestNavigation(row.Line, 1);
    }

    private bool CanAddWatch() => !string.IsNullOrWhiteSpace(NewWatch);

    /// <summary>Adds <see cref="NewWatch"/> to the watches, evaluating it at once when paused.</summary>
    [RelayCommand(CanExecute = nameof(CanAddWatch))]
    private void AddWatch()
    {
        WatchViewModel watch = new WatchViewModel(NewWatch.Trim());
        Watches.Add(watch);
        NewWatch = string.Empty;
        if (State == DebugState.Paused)
        {
            _ = EvaluateAsync(watch, _pauseId);
        }
    }

    /// <summary>Removes a watch.</summary>
    /// <param name="watch">The watch.</param>
    [RelayCommand]
    private void RemoveWatch(WatchViewModel? watch)
    {
        if (watch is not null)
        {
            Watches.Remove(watch);
        }
    }

    // Each result is applied only while the pause it was asked at is still the current one.
    private async Task EvaluateAsync(WatchViewModel watch, int pauseId)
    {
        DebugSession? session = _session;
        if (session is null)
        {
            return;
        }

        DebugEvaluation result = await session.EvaluateAsync(watch.Expression);
        if (pauseId == _pauseId && State == DebugState.Paused)
        {
            watch.Value = result.Text;
            watch.IsError = !result.Succeeded;
        }
    }

    private void ResetWatches()
    {
        foreach (WatchViewModel watch in Watches)
        {
            watch.Value = DebugEvaluation.NotPaused.Text;
            watch.IsError = false;
        }
    }

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (XsltDocumentViewModel document in e.OldItems.OfType<XsltDocumentViewModel>())
            {
                document.BreakpointsChanged -= OnBreakpointsChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (XsltDocumentViewModel document in e.NewItems.OfType<XsltDocumentViewModel>())
            {
                document.BreakpointsChanged += OnBreakpointsChanged;
            }
        }

        RebuildBreakpointRows();
    }

    // Brings the rows in line with the documents, keeping the rows that are still right (one may be in the middle of being edited).
    private void RebuildBreakpointRows()
    {
        List<(XsltDocumentViewModel Document, int Line)> wanted = new List<(XsltDocumentViewModel, int)>();
        foreach (XsltDocumentViewModel document in _documents.OfType<XsltDocumentViewModel>())
        {
            foreach (int line in document.Breakpoints)
            {
                wanted.Add((document, line));
            }
        }

        for (int i = Breakpoints.Count - 1; i >= 0; i--)
        {
            BreakpointRowViewModel row = Breakpoints[i];
            if (!wanted.Contains((row.Document, row.Line)))
            {
                Breakpoints.RemoveAt(i);
            }
        }

        for (int i = 0; i < wanted.Count; i++)
        {
            if (i < Breakpoints.Count && ReferenceEquals(Breakpoints[i].Document, wanted[i].Document) && Breakpoints[i].Line == wanted[i].Line)
            {
                Breakpoints[i].Refresh();
            }
            else
            {
                Breakpoints.Insert(i, new BreakpointRowViewModel(wanted[i].Document, wanted[i].Line));
            }
        }
    }

    private bool CanStart() => State == DebugState.Idle
        ? _transform.SourceDocument is not null && _transform.StylesheetDocument is not null && !_transform.RunCommand.IsRunning
        : State == DebugState.Paused;

    private bool IsPaused() => State == DebugState.Paused;

    private bool IsActive() => State != DebugState.Idle;

    /// <summary>Starts debugging and runs to the first breakpoint, or continues from a pause.</summary>
    [RelayCommand(CanExecute = nameof(CanStart), AllowConcurrentExecutions = true)]
    private Task StartOrContinueAsync() => State == DebugState.Paused ? Resume(DebugStepKind.Continue) : StartAsync(pauseAtStart: false);

    /// <summary>Starts debugging paused at the first instruction, or steps into the next one from a pause.</summary>
    [RelayCommand(CanExecute = nameof(CanStart), AllowConcurrentExecutions = true)]
    private Task StepIntoAsync() => State == DebugState.Paused ? Resume(DebugStepKind.StepInto) : StartAsync(pauseAtStart: true);

    /// <summary>Runs to the next instruction at this template depth or shallower.</summary>
    [RelayCommand(CanExecute = nameof(IsPaused))]
    private Task StepOverAsync() => Resume(DebugStepKind.StepOver);

    /// <summary>Runs to the next instruction in the calling template.</summary>
    [RelayCommand(CanExecute = nameof(IsPaused))]
    private Task StepOutAsync() => Resume(DebugStepKind.StepOut);

    /// <summary>Ends the session.</summary>
    [RelayCommand(CanExecute = nameof(IsActive))]
    private void Stop()
    {
        _session?.Stop();
        _cancelRun?.Invoke();
    }

    private Task Resume(DebugStepKind kind)
    {
        _session?.Resume(kind);
        return Task.CompletedTask;
    }

    private async Task StartAsync(bool pauseAtStart)
    {
        DocumentViewModel? source = _transform.SourceDocument;
        DocumentViewModel? stylesheet = _transform.StylesheetDocument;
        if (source is null || stylesheet is null)
        {
            return;
        }

        DebugSession session = new DebugSession(stylesheet.FilePath, pauseAtStart);
        session.Paused += OnPaused;
        session.Resumed += OnResumed;
        _session = session;
        using CancellationTokenSource cancel = new CancellationTokenSource();
        _cancelRun = cancel.Cancel;
        SetLocked(true);
        SyncBreakpoints();

        State = DebugState.Running;
        Status = "Running to a breakpoint...";
        TransformResult? result = null;
        try
        {
            result = await _service.RunAsync(
                new TransformRequest(source.Text, source.FilePath, stylesheet.Text, stylesheet.FilePath, Debugger: session),
                cancel.Token);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user.
        }
        finally
        {
            session.Paused -= OnPaused;
            session.Resumed -= OnResumed;
            ClearPause();
            SetLocked(false);
            _session = null;
            _cancelRun = null;
            session.Dispose();
            State = DebugState.Idle;
            ResetWatches();
        }

        if (result is null || result.Cancelled)
        {
            Status = "Debugging stopped.";
            return;
        }

        _transform.Apply(result);
        Status = result.Success ? "Debugging finished." : "Debugging ended with an error; see Messages.";
    }

    private void OnPaused(DebugSnapshot snapshot)
    {
        CallStack.Clear();
        foreach (DebugFrame frame in snapshot.Frames)
        {
            CallStack.Add(frame);
        }

        Variables.Clear();
        foreach (DebugVariable variable in snapshot.Variables)
        {
            Variables.Add(variable);
        }

        Context = snapshot.Context;
        MarkCurrentLine(snapshot);
        State = DebugState.Paused;
        Status = "Paused at line " + snapshot.Line.ToString(CultureInfo.InvariantCulture)
            + (snapshot.ModuleUri is null ? string.Empty : " of " + System.IO.Path.GetFileName(snapshot.ModuleUri))
            + (snapshot.Note is null ? string.Empty : ". " + snapshot.Note);
        int pauseId = ++_pauseId;
        foreach (WatchViewModel watch in Watches.ToList())
        {
            _ = EvaluateAsync(watch, pauseId);
        }

        PauseReached?.Invoke(this, EventArgs.Empty);
    }

    private void OnResumed()
    {
        ClearMark();
        State = DebugState.Running;
        Status = "Running...";
        _pauseId++;
        ResetWatches();
    }

    private void ClearPause()
    {
        ClearMark();
        CallStack.Clear();
        Variables.Clear();
        Context = null;
    }

    // Shows where the run is: the line is marked in the document that holds it, and that document is brought forward.
    private void MarkCurrentLine(DebugSnapshot snapshot)
    {
        ClearMark();
        DocumentViewModel? target = snapshot.ModuleUri is null ? _transform.StylesheetDocument : _findModule(snapshot.ModuleUri);
        if (target is not XsltDocumentViewModel xslt)
        {
            return;
        }

        _marked = xslt;
        xslt.CurrentDebugLine = snapshot.Line;
        _activate(xslt);
        xslt.RequestNavigation(snapshot.Line, Math.Max(snapshot.Column, 1), takeFocus: false);
    }

    private void ClearMark()
    {
        if (_marked is not null)
        {
            _marked.CurrentDebugLine = null;
            _marked = null;
        }
    }

    // The documents cannot be edited during a session: the breakpoints and the marked line are line numbers.
    private void SetLocked(bool locked)
    {
        foreach (DocumentViewModel document in _documents.Where(d => d.Kind == DocumentKind.Xslt || ReferenceEquals(d, _transform.SourceDocument)))
        {
            document.IsReadOnly = locked;
        }
    }

    private void OnBreakpointsChanged(object? sender, EventArgs e)
    {
        SyncBreakpoints();
        RebuildBreakpointRows();
    }

    private void SyncBreakpoints()
    {
        if (_session is null)
        {
            return;
        }

        foreach (XsltDocumentViewModel document in _documents.OfType<XsltDocumentViewModel>())
        {
            if (ReferenceEquals(document, _transform.StylesheetDocument))
            {
                _session.SetBreakpoints(string.Empty, document.BreakpointConditions());
            }
            else if (document.FilePath is not null)
            {
                _session.SetBreakpoints(System.IO.Path.GetFullPath(document.FilePath), document.BreakpointConditions());
            }
        }
    }

    private void OnTransformChanged(object? sender, PropertyChangedEventArgs e) => RefreshStartCommands();

    private void RefreshStartCommands()
    {
        StartOrContinueCommand.NotifyCanExecuteChanged();
        StepIntoCommand.NotifyCanExecuteChanged();
    }
}
