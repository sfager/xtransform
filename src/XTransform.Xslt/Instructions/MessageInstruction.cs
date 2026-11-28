// XSLT 2.0 §17 — xsl:message
//   The content (the select value, then the sequence constructor) is evaluated into a document node and handed to the host;
//   the result tree is not affected. terminate="yes" ends the transformation with XTMM9000 once the message is delivered.

using XTransform.Serialization;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>Compiled <c>xsl:message</c>.</summary>
internal sealed class MessageInstruction : XsltInstruction
{
    /// <summary>Initializes an xsl:message instruction.</summary>
    public MessageInstruction(BoundExpression? select, XsltInstruction? body, CompiledAvt? terminate, string? baseUri, SourceSpan location)
        : base(location)
    {
        Select = select;
        Body = body;
        Terminate = terminate;
        BaseUri = baseUri;
    }

    /// <summary>The select attribute, or null.</summary>
    public BoundExpression? Select { get; }

    /// <summary>The sequence constructor, or null when the element is empty.</summary>
    public XsltInstruction? Body { get; }

    /// <summary>The terminate attribute (an attribute value template), or null for "no".</summary>
    public CompiledAvt? Terminate { get; }

    /// <summary>The base URI of the document node that forms the message.</summary>
    public string? BaseUri { get; }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        bool terminate = false;
        if (Terminate is not null)
        {
            string value = Terminate.Stringify(context, run).Trim();
            switch (value)
            {
                case "yes":
                case "true":
                case "1":
                    terminate = true;
                    break;
                case "no":
                case "false":
                case "0":
                    break;
                default:
                    throw new XsltDynamicException(
                        XsltErrors.XTDE0030,
                        $"The terminate attribute of xsl:message must be yes or no, got '{value}'",
                        Location);
            }
        }

        XsltMessageSink? sink = run.Hooks.MessageSink;
        if (sink is null && !terminate)
        {
            return;
        }

        TreeBuilder tree = new TreeBuilder(run.NamePool, BaseUri);
        SequenceNormalizer normalizer = new SequenceNormalizer(tree, run.NamePool);
        normalizer.StartDocument();
        run.TemporaryOutputDepth++;
        try
        {
            if (Select is not null)
            {
                IXdmIterator iter = Select.Iterate(context, run);
                XdmItem? item;
                while ((item = iter.Next()) is not null)
                {
                    normalizer.Append(item);
                }
            }

            Body?.Execute(context, normalizer, run);
        }
        finally
        {
            run.TemporaryOutputDepth--;
        }

        normalizer.EndDocument();
        XdmNode document = tree.Build();
        string text = document.GetStringValue();
        sink?.Invoke(text, XdmSequence.Of(document), terminate, Location);

        if (terminate)
        {
            throw new XsltDynamicException(XsltErrors.XTMM9000, "Processing terminated by xsl:message: " + text, Location);
        }
    }
}
