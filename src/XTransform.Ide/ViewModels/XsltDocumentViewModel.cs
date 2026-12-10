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
    private readonly SortedSet<int> _breakpoints = new SortedSet<int>();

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
    public IReadOnlyCollection<int> Breakpoints => _breakpoints;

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
            _breakpoints.Add(line);
        }

        BreakpointsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Replaces the breakpoints, for restoring remembered ones; does not raise <see cref="BreakpointsChanged"/>.</summary>
    /// <param name="lines">The 1-based lines.</param>
    public void RestoreBreakpoints(IEnumerable<int> lines)
    {
        _breakpoints.Clear();
        foreach (int line in lines.Where(l => l >= 1))
        {
            _breakpoints.Add(line);
        }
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
    public List<int> BreakpointLines() => _breakpoints.ToList();
}
