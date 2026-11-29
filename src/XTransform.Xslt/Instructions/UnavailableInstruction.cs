using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>
/// An instruction this processor does not have: an XSLT element it does not know (met under forwards-compatible processing) or an
/// extension instruction. Its <c>xsl:fallback</c> children run in its place; with none, evaluating it is the dynamic error XTDE1450
/// (XSLT 2.0 §3.9, §18.2).
/// </summary>
internal sealed class UnavailableInstruction : XsltInstruction
{
    private readonly string _name;
    private readonly XsltInstruction? _fallback;

    /// <summary>Initializes the instruction with the display name of the element and the compiled fallback content, if any.</summary>
    public UnavailableInstruction(string name, XsltInstruction? fallback, SourceSpan location)
        : base(location)
    {
        _name = name;
        _fallback = fallback;
    }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        if (_fallback is null)
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE1450,
                $"The instruction {_name} is not available and has no xsl:fallback",
                Location);
        }

        _fallback.Execute(context, receiver, run);
    }
}
