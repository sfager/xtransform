using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Text;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Fakes;

/// <summary>An in-memory file system.</summary>
internal sealed class FakeFileService : IFileService
{
    public Dictionary<string, FileContent> Files { get; } = new Dictionary<string, FileContent>(StringComparer.OrdinalIgnoreCase);

    public List<string> Writes { get; } = new List<string>();

    public bool FailWrites { get; set; }

    private readonly Dictionary<string, DateTime> _stamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    private int _clock;

    /// <summary>Changes a file as another program would: new text and a later time stamp.</summary>
    public void ChangeExternally(string path, string text)
    {
        Files[path] = new FileContent(text, new UTF8Encoding(false));
        _stamps[path] = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(++_clock);
    }

    /// <summary>Deletes a file as another program would.</summary>
    public void DeleteExternally(string path)
    {
        Files.Remove(path);
        _stamps.Remove(path);
    }

    public DateTime? GetLastWriteTimeUtc(string path) =>
        Files.ContainsKey(path) ? (_stamps.TryGetValue(path, out DateTime stamp) ? stamp : new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)) : null;

    public FileContent Read(string path) =>
        Files.TryGetValue(path, out FileContent? content) ? content : throw new FileNotFoundException("No such file", path);

    public void Write(string path, string text, Encoding encoding)
    {
        if (FailWrites)
        {
            throw new IOException("Disk full");
        }

        Files[path] = new FileContent(text, encoding);
        _stamps[path] = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(++_clock);
        Writes.Add(path);
    }
}

/// <summary>Returns the paths the test queued, or null (cancelled) when none is left.</summary>
internal sealed class FakeFileDialogService : IFileDialogService
{
    public Queue<string?> OpenAnswers { get; } = new Queue<string?>();

    public Queue<string?> SaveAnswers { get; } = new Queue<string?>();

    public string? LastSuggestedName { get; private set; }

    public Queue<string?> SchemaAnswers { get; } = new Queue<string?>();

    public string? PickOpenFile() => OpenAnswers.Count > 0 ? OpenAnswers.Dequeue() : null;

    public string? PickSchemaFile() => SchemaAnswers.Count > 0 ? SchemaAnswers.Dequeue() : null;

    public string? PickSaveFile(string suggestedName)
    {
        LastSuggestedName = suggestedName;
        return SaveAnswers.Count > 0 ? SaveAnswers.Dequeue() : null;
    }
}

/// <summary>Records what the user was told and answers save prompts with a preset choice.</summary>
internal sealed class FakeMessageService : IMessageService
{
    public SaveChoice Choice { get; set; } = SaveChoice.Cancel;

    public List<string> Prompts { get; } = new List<string>();

    public List<string> Errors { get; } = new List<string>();

    public SaveChoice ConfirmSave(string documentName)
    {
        Prompts.Add(documentName);
        return Choice;
    }

    public void ShowError(string title, string message) => Errors.Add(title);

    public bool ConfirmAnswer { get; set; }

    public List<string> Confirms { get; } = new List<string>();

    public bool Confirm(string title, string message)
    {
        Confirms.Add(message);
        return ConfirmAnswer;
    }
}

/// <summary>Collects scheduled work instead of running it; <see cref="Flush"/> runs what was not cancelled, in order.</summary>
internal sealed class FakeWorkScheduler : IWorkScheduler
{
    private readonly List<Job> _jobs = new List<Job>();

    public int ScheduledCount { get; private set; }

    public int CancelledCount { get; private set; }

    public TimeSpan LastDelay { get; private set; }

    public IDisposable Schedule<T>(TimeSpan delay, Func<CancellationToken, T> work, Action<T> deliver)
    {
        ScheduledCount++;
        LastDelay = delay;
        CancellationTokenSource cts = new CancellationTokenSource();
        Job job = new Job(cts, () => deliver(work(cts.Token)));
        _jobs.Add(job);
        return new Handle(this, job);
    }

    /// <summary>Runs every job that is still live.</summary>
    public void Flush()
    {
        foreach (Job job in _jobs.ToArray())
        {
            if (!job.Cts.IsCancellationRequested)
            {
                job.Run();
                job.Completed = true;
            }
        }

        _jobs.Clear();
    }

    private sealed class Job
    {
        public Job(CancellationTokenSource cts, Action run)
        {
            Cts = cts;
            Run = run;
        }

        public CancellationTokenSource Cts { get; }

        public Action Run { get; }

        public bool Completed { get; set; }
    }

    private sealed class Handle : IDisposable
    {
        private readonly FakeWorkScheduler _owner;
        private readonly Job _job;

        public Handle(FakeWorkScheduler owner, Job job)
        {
            _owner = owner;
            _job = job;
        }

        public void Dispose()
        {
            if (!_job.Completed && !_job.Cts.IsCancellationRequested)
            {
                _job.Cts.Cancel();
                _owner.CancelledCount++;
            }
        }
    }
}

/// <summary>Returns a canned result; with a gate it waits for the test to finish the run (or cancels it).</summary>
internal sealed class FakeTransformService : ITransformService
{
    public List<TransformRequest> Requests { get; } = new List<TransformRequest>();

    public TransformResult Result { get; set; } = Ok("<out/>");

    public System.Threading.Tasks.TaskCompletionSource<TransformResult>? Gate { get; set; }

    public static TransformResult Ok(string output, string method = "xml") =>
        new TransformResult(true, false, output, method, Array.Empty<ResultDocument>(), Array.Empty<TransformDiagnostic>(), TimeSpan.FromMilliseconds(5));

    public System.Threading.Tasks.Task<TransformResult> RunAsync(TransformRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (Gate is { } gate)
        {
            cancellationToken.Register(() => gate.TrySetCanceled(cancellationToken));
            return gate.Task;
        }

        return System.Threading.Tasks.Task.FromResult(Result);
    }
}

/// <summary>Returns a canned result; with a gate it waits for the test to finish the evaluation (or cancels it).</summary>
internal sealed class FakeXPathService : IXPathService
{
    public List<XPathRequest> Requests { get; } = new List<XPathRequest>();

    public XPathQueryResult Result { get; set; } = new XPathQueryResult(Array.Empty<XPathItem>(), null, false, TimeSpan.FromMilliseconds(2));

    public System.Threading.Tasks.TaskCompletionSource<XPathQueryResult>? Gate { get; set; }

    public List<NamespaceBinding> RootNamespaces { get; } = new List<NamespaceBinding>();

    public System.Threading.Tasks.Task<XPathQueryResult> EvaluateAsync(XPathRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (Gate is { } gate)
        {
            cancellationToken.Register(() => gate.TrySetCanceled(cancellationToken));
            return gate.Task;
        }

        return System.Threading.Tasks.Task.FromResult(Result);
    }

    public IReadOnlyList<NamespaceBinding> ReadRootNamespaces(string sourceText) => new List<NamespaceBinding>(RootNamespaces);
}
