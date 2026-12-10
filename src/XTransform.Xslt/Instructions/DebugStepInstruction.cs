using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>
/// Wraps an instruction so that a debugger is asked before it runs. Only stylesheets compiled with debugging enabled contain these,
/// so a normal run pays nothing for them.
/// </summary>
internal sealed class DebugStepInstruction : XsltInstruction
{
    /// <summary>Wraps <paramref name="inner"/>.</summary>
    public DebugStepInstruction(XsltInstruction inner)
        : base(inner.Location)
    {
        Inner = inner;
    }

    /// <summary>The instruction that runs after the debugger has been asked.</summary>
    public XsltInstruction Inner { get; }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        context.CheckCancellation();
        if (run.Hooks.DebugStep is { } step && !step(run, context, Location))
        {
            // The debugger asked to stop: end the run as a cancellation, the same way a cancelled token does.
            throw new System.OperationCanceledException("The debugger stopped the transformation");
        }

        Inner.Execute(context, receiver, run);
    }
}
