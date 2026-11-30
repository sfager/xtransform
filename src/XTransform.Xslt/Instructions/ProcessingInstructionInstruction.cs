// XSLT 2.0 §11.7 — xsl:processing-instruction
//   @name is an AVT producing the target NCName; content is from @select or body.

using System.Text;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>Compiled <c>xsl:processing-instruction</c>.</summary>
internal sealed class ProcessingInstructionInstruction : XsltInstruction
{
    /// <summary>Initializes a processing-instruction constructor.</summary>
    public ProcessingInstructionInstruction(
        CompiledAvt name,
        BoundExpression? select,
        XsltInstruction? body,
        SourceSpan location)
        : base(location)
    {
        Name = name;
        Select = select;
        Body = body;
    }

    /// <summary>The compiled @name AVT (target).</summary>
    public CompiledAvt Name { get; }

    /// <summary>Compiled @select; null when the body produces the value.</summary>
    public BoundExpression? Select { get; }

    /// <summary>The optional body.</summary>
    public XsltInstruction? Body { get; }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        string target = Name.Stringify(context, run).Trim();

        // XSLT 2.0 §11.5 (XTDE0890): the target must be an NCName, and not xml in any case.
        if (!LexicalNames.IsNCName(target) || string.Equals(target, "xml", System.StringComparison.OrdinalIgnoreCase))
        {
            throw new XsltDynamicException(XsltErrors.XTDE0890, $"'{target}' is not a valid name for a processing instruction", Location);
        }

        string data;
        if (Select is not null)
        {
            data = SimpleContent.Join(Select.Iterate(context, run), " ");
        }
        else if (Body is not null)
        {
            // XSLT 2.0 §5.7.2: the content is atomized and joined with a single space, adjacent text nodes merged.
            SequenceResultReceiver collector = new SequenceResultReceiver(run.NamePool);
            Body.ExecuteTemporary(context, collector, run);
            data = SimpleContent.Join(collector.ToSequence().GetIterator(), " ");
        }
        else
        {
            data = string.Empty;
        }

        receiver.ProcessingInstruction(target, data);
    }
}
