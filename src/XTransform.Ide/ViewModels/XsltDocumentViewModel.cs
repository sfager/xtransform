using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>An XSLT stylesheet.</summary>
internal sealed partial class XsltDocumentViewModel : DocumentViewModel
{
    // Line -> condition (an XPath expression; null for none).
    private readonly SortedDictionary<int, string?> _breakpoints = new SortedDictionary<int, string?>();

    /// <summary>The line the debugger is paused at in this document, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private int? _currentDebugLine;

    /// <summary>Creates an XSLT document.</summary>
    /// <param name="untitledName">The name shown while the document has no file.</param>
    /// <param name="filePath">The file the text came from, or <see langword="null"/>.</param>
    /// <param name="text">The initial text.</param>
    /// <param name="encoding">The encoding to save with.</param>
    /// <param name="services">The services the document uses.</param>
    public XsltDocumentViewModel(string untitledName, string? filePath, string text, Encoding encoding, DocumentServices services)
        : base(untitledName, filePath, text, encoding, services)
    {
    }

    /// <summary>Raised when a breakpoint is set or cleared.</summary>
    public event EventHandler? BreakpointsChanged;

    /// <inheritdoc />
    public override DocumentKind Kind => DocumentKind.Xslt;

    /// <summary>The lines with a breakpoint, in order. They are line numbers: editing the text does not move them.</summary>
    public IReadOnlyCollection<int> Breakpoints => _breakpoints.Keys;

    /// <summary>The lines whose breakpoint has a condition.</summary>
    public IReadOnlyCollection<int> ConditionalBreakpoints => _breakpoints.Where(b => b.Value is not null).Select(b => b.Key).ToList();

    /// <summary>The condition of the breakpoint on <paramref name="line"/>.</summary>
    /// <param name="line">The 1-based line.</param>
    /// <returns>The XPath expression, or <see langword="null"/> when there is no breakpoint or it has no condition.</returns>
    public string? ConditionOf(int line) => _breakpoints.TryGetValue(line, out string? condition) ? condition : null;

    /// <summary>Gives the breakpoint on <paramref name="line"/> a condition, or removes it (blank text).</summary>
    /// <param name="line">The 1-based line; nothing happens when there is no breakpoint on it.</param>
    /// <param name="condition">An XPath expression the debugger evaluates when the line is reached; the run pauses only when its effective boolean value is true.</param>
    public void SetCondition(int line, string? condition)
    {
        string? normalized = string.IsNullOrWhiteSpace(condition) ? null : condition!.Trim();
        if (!_breakpoints.TryGetValue(line, out string? current) || string.Equals(current, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _breakpoints[line] = normalized;
        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Every breakpoint with its condition, for the debugger.</summary>
    /// <returns>Line to condition (null for none).</returns>
    public Dictionary<int, string?> BreakpointConditions() => new Dictionary<int, string?>(_breakpoints);

    /// <summary>Sets a breakpoint on <paramref name="line"/>, or clears it when there is one.</summary>
    /// <param name="line">The 1-based line.</param>
    public void ToggleBreakpoint(int line)
    {
        if (line < 1)
        {
            return;
        }

        if (!_breakpoints.Remove(line))
        {
            _breakpoints.Add(line, null);
        }

        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Replaces the breakpoints, for restoring remembered ones; does not raise <see cref="BreakpointsChanged"/>.</summary>
    /// <param name="lines">The 1-based lines.</param>
    /// <param name="conditions">Conditions by line; may be <see langword="null"/>.</param>
    public void RestoreBreakpoints(IEnumerable<int> lines, IReadOnlyDictionary<int, string>? conditions = null)
    {
        _breakpoints.Clear();
        foreach (int line in lines.Where(l => l >= 1))
        {
            string? condition = null;
            if (conditions is not null && conditions.TryGetValue(line, out string? text) && !string.IsNullOrWhiteSpace(text))
            {
                condition = text.Trim();
            }

            _breakpoints[line] = condition;
        }
    }

    // Breakpoints stay on the line of code they were set on: they move with the lines, and one whose line was removed goes (with its condition).
    /// <inheritdoc />
    protected override void TextEdited(string oldText, string newText)
    {
        if (_breakpoints.Count == 0)
        {
            return;
        }

        Dictionary<int, int> moved = LineMapper.Map(oldText, newText, _breakpoints.Keys.ToList());
        bool changed = moved.Count != _breakpoints.Count || moved.Any(m => m.Key != m.Value);
        if (!changed)
        {
            return;
        }

        SortedDictionary<int, string?> follow = new SortedDictionary<int, string?>();
        foreach (KeyValuePair<int, string?> breakpoint in _breakpoints)
        {
            if (moved.TryGetValue(breakpoint.Key, out int line))
            {
                follow[line] = breakpoint.Value;
            }
        }

        _breakpoints.Clear();
        foreach (KeyValuePair<int, string?> breakpoint in follow)
        {
            _breakpoints.Add(breakpoint.Key, breakpoint.Value);
        }

        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Clears every breakpoint.</summary>
    public void ClearBreakpoints()
    {
        if (_breakpoints.Count == 0)
        {
            return;
        }

        _breakpoints.Clear();
        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The breakpoints as a list, for tests and the debugger.</summary>
    /// <returns>The lines.</returns>
    public List<int> BreakpointLines() => _breakpoints.Keys.ToList();
}
