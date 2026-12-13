using System.Collections.Generic;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.Xslt;

namespace XTransform;

/// <summary>What a debugger tells the engine to do after it has been given control at a step.</summary>
internal enum XsltDebugAction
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
internal interface IXsltDebugger
{
    /// <summary>The instruction at <paramref name="state"/> is about to run.</summary>
    /// <param name="state">Where the run is; valid only during this call.</param>
    /// <returns>Whether to go on or to stop.</returns>
    public XsltDebugAction BeforeInstruction(XsltDebugState state);
}

/// <summary>A variable visible at a step.</summary>
internal sealed class XsltDebugVariable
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
internal sealed class XsltDebugState
{
    private readonly XsltRunState _run;
    private readonly DynamicContext _context;
    private readonly DebugStaticContext _static;
    private IReadOnlyList<XsltTraceFrame>? _callStack;
    private IReadOnlyList<XsltDebugVariable>? _variables;

    internal XsltDebugState(XsltRunState run, DynamicContext context, SourceSpan location, DebugStaticContext staticContext)
    {
        _run = run;
        _context = context;
        _static = staticContext;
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

    /// <summary>Evaluates an XPath 2.0 expression as if it were written at the instruction about to run: it sees the variables in scope, the context item, the namespaces and the stylesheet's functions. Only during the <see cref="IXsltDebugger.BeforeInstruction"/> call this state was given to; the debugger is not asked about instructions the expression runs (a function body).</summary>
    /// <param name="xpath">The expression.</param>
    /// <returns>Its value, truncated to 1,000 items.</returns>
    /// <exception cref="XTransformException">The expression has a static error (XPST0003, XPST0008, XPST0017, ...) or fails when evaluated.</exception>
    public XdmSequence Evaluate(string xpath)
    {
        Require(xpath);
        _run.DebugSuppressDepth++;
        try
        {
            return _static.Evaluate(xpath, _context, _run);
        }
        finally
        {
            _run.DebugSuppressDepth--;
        }
    }

    /// <summary>Evaluates an expression as <see cref="Evaluate"/> does and takes its effective boolean value (XPath 2.0 section 2.4.3), for a breakpoint condition.</summary>
    /// <param name="xpath">The expression.</param>
    /// <returns>The effective boolean value.</returns>
    /// <exception cref="XTransformException">The expression has a static error, fails when evaluated, or has no effective boolean value (FORG0006).</exception>
    public bool EvaluateBoolean(string xpath)
    {
        Require(xpath);
        _run.DebugSuppressDepth++;
        try
        {
            return _static.EvaluateBoolean(xpath, _context, _run);
        }
        finally
        {
            _run.DebugSuppressDepth--;
        }
    }

    private static void Require(string xpath)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (xpath is null)
        {
            throw new System.ArgumentNullException(nameof(xpath));
        }
#pragma warning restore CA1510
    }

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
