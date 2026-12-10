using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>What the debugger does when a paused run is resumed.</summary>
internal enum DebugStepKind
{
    /// <summary>Run until a breakpoint or the end.</summary>
    Continue,

    /// <summary>Pause at the next instruction, even inside a called template.</summary>
    StepInto,

    /// <summary>Pause at the next instruction at the same template depth or shallower, running called templates through.</summary>
    StepOver,

    /// <summary>Pause at the next instruction in the calling template (a shallower depth).</summary>
    StepOut,
}

/// <summary>One template in the call stack of a pause, with the place execution has reached in it.</summary>
/// <param name="Name">The template's name or match pattern.</param>
/// <param name="ModuleUri">The module of <paramref name="Line"/>; <see langword="null"/> for the principal stylesheet.</param>
/// <param name="Line">The 1-based line reached in this template: the instruction about to run for the innermost, the call for the others.</param>
/// <param name="Column">The 1-based column.</param>
internal sealed record DebugFrame(string Name, string? ModuleUri, int Line, int Column);

/// <summary>A variable visible at a pause.</summary>
/// <param name="Name">The variable name.</param>
/// <param name="Value">A short rendering of its value.</param>
/// <param name="IsGlobal">True for a global variable or parameter.</param>
internal sealed record DebugVariable(string Name, string Value, bool IsGlobal);

/// <summary>Where a paused run is, in terms the IDE shows. A copy: it stays valid after the run goes on.</summary>
/// <param name="ModuleUri">The module of the next instruction; <see langword="null"/> for the principal stylesheet.</param>
/// <param name="Line">Its 1-based line.</param>
/// <param name="Column">Its 1-based column.</param>
/// <param name="Depth">Active template calls.</param>
/// <param name="Frames">The call stack, outermost first.</param>
/// <param name="Variables">The visible variables, innermost first.</param>
/// <param name="Context">A rendering of the context item, or <see langword="null"/> when there is none.</param>
/// <param name="Note">Why the run paused when that is not obvious (a breakpoint condition that failed), or <see langword="null"/>.</param>
internal sealed record DebugSnapshot(
    string? ModuleUri,
    int Line,
    int Column,
    int Depth,
    IReadOnlyList<DebugFrame> Frames,
    IReadOnlyList<DebugVariable> Variables,
    string? Context,
    string? Note = null);

/// <summary>The outcome of evaluating a watch expression at a pause.</summary>
/// <param name="Succeeded">True when <paramref name="Text"/> is the value; false when it is an error message or the run was not paused.</param>
/// <param name="Text">The value rendered as text, or what went wrong (the error code and message).</param>
internal sealed record DebugEvaluation(bool Succeeded, string Text)
{
    /// <summary>The result for an expression that arrived when the run was not paused.</summary>
    public static DebugEvaluation NotPaused { get; } = new DebugEvaluation(false, "(not paused)");
}
