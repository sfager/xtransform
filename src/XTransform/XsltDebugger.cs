using System.Collections.Generic;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.Xslt;

namespace XTransform;

/// <summary>What a debugger tells the engine to do after it has been given control at a step.</summary>
public enum XsltDebugAction
{
    /// <summary>Run the instruction and go on.</summary>
    Continue,

    /// <summary>End the transformation now, with <see cref="System.OperationCanceledException"/>.</summary>
    Stop,
}

/// <summary>
/// A debugger: asked before each instruction of a stylesheet compiled with <see cref="XsltCompilerOptions.EnableDebugging"/> runs. The
/// call is made on the thread running the transformation, so an implementation pauses the run simply by not returning, and decides
/// for itself (from breakpoints and the depth in <see cref="XsltDebugState.Depth"/>) whether to pause at this step.
/// </summary>
public interface IXsltDebugger
{
    /// <summary>The instruction at <paramref name="state"/> is about to run.</summary>
    /// <param name="state">Where the run is; valid only during this call.</param>
    /// <returns>Whether to go on or to stop.</returns>
    public XsltDebugAction BeforeInstruction(XsltDebugState state);
}

/// <summary>A variable visible at a step.</summary>
public sealed class XsltDebugVariable
{
    internal XsltDebugVariable(QName name, XdmSequence value, bool isGlobal)
    {
        Name = name;
        Value = value;
        IsGlobal = isGlobal;
    }

    /// <summary>The variable name.</summary>
    public QName Name { get; }

    /// <summary>Its current value.</summary>
    public XdmSequence Value { get; }

    /// <summary>True for a global variable or parameter, false for a local one.</summary>
    public bool IsGlobal { get; }
}

/// <summary>Where a debugged run is at a step. Valid only during the <see cref="IXsltDebugger.BeforeInstruction"/> call that was given it.</summary>
public sealed class XsltDebugState
{
    private readonly XsltRunState _run;
    private readonly DynamicContext _context;
    private IReadOnlyList<XsltTraceFrame>? _callStack;
    private IReadOnlyList<XsltDebugVariable>? _variables;

    internal XsltDebugState(XsltRunState run, DynamicContext context, SourceSpan location)
    {
        _run = run;
        _context = context;
        Location = location;
    }

    /// <summary>The position in the stylesheet of the instruction about to run.</summary>
    public SourceSpan Location { get; }

    /// <summary>The number of template calls active (0 outside any template, 1 in the outermost). A function body is part of the template that called it.</summary>
    public int Depth => _run.Depth;

    /// <summary>The active template calls, outermost first; the last is the template the instruction is in.</summary>
    public IReadOnlyList<XsltTraceFrame> CallStack => _callStack ??= BuildCallStack();

    /// <summary>The variables the instruction can see, innermost first; only global variables already evaluated are included.</summary>
    public IReadOnlyList<XsltDebugVariable> Variables => _variables ??= BuildVariables();

    /// <summary>The context item, or <see langword="null"/> when there is none.</summary>
    public XdmItem? ContextItem => _context.ContextItem;

    /// <summary>The context position, or 0 when there is no context item.</summary>
    public int ContextPosition => _context.ContextItem is null ? 0 : _context.ContextPosition;

    /// <summary>The context size, or 0 when there is no context item.</summary>
    public int ContextSize => _context.ContextItem is null ? 0 : _context.ContextSize;

    private List<XsltTraceFrame> BuildCallStack()
    {
        List<XsltTraceFrame> frames = new List<XsltTraceFrame>(_run.CallStack.Count);
        for (int i = 0; i < _run.CallStack.Count; i++)
        {
            TemplateFrame frame = _run.CallStack[i];
            frames.Add(new XsltTraceFrame(XsltTraceFrameKind.Template, frame.Template.Name, frame.Template.MatchPattern, frame.Template.Location, frame.CallSite, i + 1));
        }

        return frames;
    }

    private List<XsltDebugVariable> BuildVariables()
    {
        List<VisibleVariable> visible = _run.VisibleVariables();
        List<XsltDebugVariable> variables = new List<XsltDebugVariable>(visible.Count);
        foreach (VisibleVariable v in visible)
        {
            variables.Add(new XsltDebugVariable(v.Name, v.Value, v.IsGlobal));
        }

        return variables;
    }
}
