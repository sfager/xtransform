using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using XTransform.Xdm;

namespace XTransform.Ide.Services;

/// <summary>
/// One run under the debugger. The engine asks it before every instruction (on the thread running the transformation); it decides
/// whether to pause (a breakpoint, or the step the user asked for), and a pause is simply not returning until the user resumes.
/// </summary>
internal sealed class DebugSession : IXsltDebugger, IDisposable
{
    private const int MaxValueCharacters = 120;
    private const int MaxItemsShown = 5;

    private readonly string? _stylesheetPath;
    private readonly Action<Action> _post;
    private readonly object _lock = new object();
    private readonly Dictionary<string, HashSet<int>> _breakpoints = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _resume = new SemaphoreSlim(0);
    private DebugStepKind _mode;
    private int _depthLimit;
    private volatile bool _stopRequested;
    private volatile bool _paused;

    /// <summary>Creates a session.</summary>
    /// <param name="stylesheetPath">The principal stylesheet's file, or <see langword="null"/>; tells its positions from those of included modules.</param>
    /// <param name="pauseAtStart">True to pause before the first instruction, false to run to the first breakpoint.</param>
    /// <param name="post">Delivers an action to the thread that owns the UI; by default the synchronization context of the creating thread, or inline when it has none.</param>
    public DebugSession(string? stylesheetPath, bool pauseAtStart, Action<Action>? post = null)
    {
        _stylesheetPath = stylesheetPath;
        _mode = pauseAtStart ? DebugStepKind.StepInto : DebugStepKind.Continue;
        if (post is not null)
        {
            _post = post;
        }
        else
        {
            SynchronizationContext? context = SynchronizationContext.Current;
            _post = context is null ? (action => action()) : (action => context.Post(_ => action(), null));
        }
    }

    /// <summary>Raised on the UI thread when the run pauses; the snapshot is a copy.</summary>
    public event Action<DebugSnapshot>? Paused;

    /// <summary>Raised on the UI thread when a paused run is resumed or stopped.</summary>
    public event Action? Resumed;

    /// <summary>True while the run is waiting for the user.</summary>
    public bool IsPaused => _paused;

    /// <summary>Replaces the breakpoints of one module.</summary>
    /// <param name="moduleKey">The key from <see cref="StylesheetModules.KeyOf"/>: empty for the principal stylesheet, else the module's full path.</param>
    /// <param name="lines">The 1-based lines.</param>
    public void SetBreakpoints(string moduleKey, IEnumerable<int> lines)
    {
        lock (_lock)
        {
            _breakpoints[moduleKey] = new HashSet<int>(lines);
        }
    }

    /// <summary>Lets a paused run go on.</summary>
    /// <param name="kind">How far.</param>
    public void Resume(DebugStepKind kind)
    {
        if (!_paused)
        {
            return;
        }

        _mode = kind;
        _resume.Release();
    }

    /// <summary>Ends the run: a paused one wakes up and stops, a running one stops at its next instruction.</summary>
    public void Stop()
    {
        _stopRequested = true;
        if (_paused)
        {
            _resume.Release();
        }
    }

    /// <inheritdoc />
    public XsltDebugAction BeforeInstruction(XsltDebugState state)
    {
        if (_stopRequested)
        {
            return XsltDebugAction.Stop;
        }

        if (!ShouldPause(state))
        {
            return XsltDebugAction.Continue;
        }

        DebugSnapshot snapshot = Snapshot(state);
        _paused = true;
        _post(() => Paused?.Invoke(snapshot));
        _resume.Wait();
        _paused = false;
        _post(() => Resumed?.Invoke());
        if (_stopRequested)
        {
            return XsltDebugAction.Stop;
        }

        // Where the next step is measured from: the depth at which the run was paused.
        _depthLimit = state.Depth;
        return XsltDebugAction.Continue;
    }

    /// <inheritdoc />
    public void Dispose() => _resume.Dispose();

    private bool ShouldPause(XsltDebugState state)
    {
        bool stepped = _mode switch
        {
            DebugStepKind.StepInto => true,
            DebugStepKind.StepOver => state.Depth <= _depthLimit,
            DebugStepKind.StepOut => state.Depth < _depthLimit,
            _ => false,
        };
        return stepped || HasBreakpoint(state);
    }

    private bool HasBreakpoint(XsltDebugState state)
    {
        lock (_lock)
        {
            if (_breakpoints.Count == 0)
            {
                return false;
            }

            string key = StylesheetModules.KeyOf(state.Location.ModuleUri, _stylesheetPath);
            return _breakpoints.TryGetValue(key, out HashSet<int>? lines) && lines.Contains(state.Location.Line);
        }
    }

    private DebugSnapshot Snapshot(XsltDebugState state)
    {
        // Each template shows the place it has reached: the call to the next template, and for the innermost one the pending instruction.
        IReadOnlyList<XsltTraceFrame> stack = state.CallStack;
        List<DebugFrame> frames = new List<DebugFrame>(stack.Count);
        for (int i = 0; i < stack.Count; i++)
        {
            SourceSpan place = i + 1 < stack.Count ? stack[i + 1].CallSite : state.Location;
            frames.Add(new DebugFrame(NameOf(stack[i]), StylesheetModules.Of(place.ModuleUri, _stylesheetPath), place.Line, place.Column));
        }

        List<DebugVariable> variables = state.Variables.Select(v => new DebugVariable(v.Name.LocalName, Render(v.Value), v.IsGlobal)).ToList();
        string? context = state.ContextItem is null
            ? null
            : Render(XdmSequence.Of(state.ContextItem)) + " (" + state.ContextPosition.ToString(CultureInfo.InvariantCulture) + " of " + state.ContextSize.ToString(CultureInfo.InvariantCulture) + ")";
        return new DebugSnapshot(
            StylesheetModules.Of(state.Location.ModuleUri, _stylesheetPath),
            state.Location.Line,
            state.Location.Column,
            state.Depth,
            frames,
            variables,
            context);
    }

    private static string NameOf(XsltTraceFrame frame) =>
        frame.Name is { } name ? name.LocalName : "match=\"" + frame.Match + "\"";

    // A short, single-line rendering of a value for the variables list.
    internal static string Render(XdmSequence value)
    {
        if (value.Count == 0)
        {
            return "()";
        }

        StringBuilder text = new StringBuilder();
        int shown = 0;
        foreach (XdmItem item in value)
        {
            if (shown == MaxItemsShown || text.Length >= MaxValueCharacters)
            {
                text.Append(", ...");
                break;
            }

            if (shown > 0)
            {
                text.Append(", ");
            }

            text.Append(RenderItem(item));
            shown++;
        }

        string result = text.ToString();
        if (result.Length > MaxValueCharacters)
        {
            result = string.Concat(result.AsSpan(0, MaxValueCharacters), "...".AsSpan());
        }

        return value.Count > 1 ? "(" + value.Count.ToString(CultureInfo.InvariantCulture) + ") " + result : result;
    }

    private static string RenderItem(XdmItem item)
    {
        string text = item.GetStringValue().Replace('\r', ' ').Replace('\n', ' ');
        if (item is XdmNode node)
        {
            string name = node.NodeName is { } qname ? qname.LocalName : node.NodeKind.ToString().ToLowerInvariant();
            return node.NodeKind switch
            {
                XdmNodeKind.Element => "<" + name + ">",
                XdmNodeKind.Attribute => "@" + name + "=" + text,
                XdmNodeKind.Document => "document-node()",
                XdmNodeKind.Text => "text(" + text + ")",
                _ => node.NodeKind.ToString().ToLowerInvariant() + "(" + text + ")",
            };
        }

        return text;
    }
}
