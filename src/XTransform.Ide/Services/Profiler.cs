using System;
using System.Collections.Generic;
using XTransform.Xdm;

namespace XTransform.Ide.Services;

/// <summary>
/// Times the templates and functions of a run by listening to the engine's trace. Not thread-safe: the engine calls it on the one
/// thread that runs the transformation.
/// </summary>
internal sealed class Profiler : IXsltTraceListener
{
    private readonly Func<long> _clock;
    private readonly long _ticksPerSecond;
    private readonly Dictionary<string, Accumulator> _byKey = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
    private readonly List<Active> _stack = new List<Active>();

    /// <summary>Times with the system's high-resolution clock.</summary>
    public Profiler()
        : this(System.Diagnostics.Stopwatch.GetTimestamp, System.Diagnostics.Stopwatch.Frequency)
    {
    }

    /// <summary>Times with the given clock (a tests passes a fake).</summary>
    /// <param name="clock">Returns the current time in ticks.</param>
    /// <param name="ticksPerSecond">How many ticks make a second.</param>
    public Profiler(Func<long> clock, long ticksPerSecond)
    {
        _clock = clock;
        _ticksPerSecond = ticksPerSecond;
    }

    /// <inheritdoc />
    public void Entered(XsltTraceFrame frame)
    {
        string key = KeyOf(frame);
        if (!_byKey.TryGetValue(key, out Accumulator? accumulator))
        {
            accumulator = new Accumulator(frame);
            _byKey.Add(key, accumulator);
        }

        accumulator.Calls++;
        accumulator.Active++;
        _stack.Add(new Active(accumulator, _clock()));
    }

    /// <inheritdoc />
    public void Left(XsltTraceFrame frame)
    {
        if (_stack.Count == 0)
        {
            return;
        }

        Active top = _stack[_stack.Count - 1];
        _stack.RemoveAt(_stack.Count - 1);
        long elapsed = _clock() - top.Start;
        top.Accumulator.SelfTicks += elapsed - top.ChildTicks;
        top.Accumulator.Active--;
        if (top.Accumulator.Active == 0)
        {
            // Only the outermost of a recursion counts towards the total, or a recursive template would be charged many times over.
            top.Accumulator.TotalTicks += elapsed;
        }

        if (_stack.Count > 0)
        {
            Active parent = _stack[_stack.Count - 1];
            _stack[_stack.Count - 1] = parent with { ChildTicks = parent.ChildTicks + elapsed };
        }
    }

    /// <summary>The figures so far.</summary>
    /// <param name="moduleOf">Maps a declaration's module URI to what the IDE shows (null for the principal stylesheet).</param>
    /// <returns>The report.</returns>
    public ProfileReport Report(Func<string?, string?> moduleOf)
    {
        List<ProfileEntry> entries = new List<ProfileEntry>(_byKey.Count);
        foreach (Accumulator a in _byKey.Values)
        {
            entries.Add(new ProfileEntry(
                a.Name,
                a.IsFunction,
                moduleOf(a.ModuleUri),
                a.Line,
                a.Column,
                a.Calls,
                ToTime(a.TotalTicks),
                ToTime(a.SelfTicks)));
        }

        return new ProfileReport(entries);
    }

    private TimeSpan ToTime(long ticks) => TimeSpan.FromSeconds((double)ticks / _ticksPerSecond);

    private static string KeyOf(XsltTraceFrame frame) =>
        (frame.Kind == XsltTraceFrameKind.Function ? "f|" : "t|") + frame.Location.ModuleUri + "|" + frame.Location.Line + "|" + frame.Location.Column;

    private static string NameOf(XsltTraceFrame frame)
    {
        if (frame.Name is { } name)
        {
            return string.IsNullOrEmpty(name.NamespaceUri) ? name.LocalName : name.ClarkName;
        }

        return "match=\"" + frame.Match + "\"";
    }

    private sealed class Accumulator
    {
        public Accumulator(XsltTraceFrame frame)
        {
            Name = NameOf(frame);
            IsFunction = frame.Kind == XsltTraceFrameKind.Function;
            ModuleUri = frame.Location.ModuleUri;
            Line = frame.Location.Line;
            Column = frame.Location.Column;
        }

        public string Name { get; }

        public bool IsFunction { get; }

        public string? ModuleUri { get; }

        public int Line { get; }

        public int Column { get; }

        public int Calls { get; set; }

        public int Active { get; set; }

        public long TotalTicks { get; set; }

        public long SelfTicks { get; set; }
    }

    private readonly record struct Active(Accumulator Accumulator, long Start, long ChildTicks = 0);
}
