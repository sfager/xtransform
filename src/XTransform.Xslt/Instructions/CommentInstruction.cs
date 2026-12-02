// XSLT 2.0 §11.8 — xsl:comment
//   Content comes from the body; empty-body is permitted. XTDE0450 when the resulting
//   content contains a "--" sequence or ends with "-" (illegal in XML comments).

using System.Text;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>Compiled <c>xsl:comment</c>.</summary>
internal sealed class CommentInstruction : XsltInstruction
{
    /// <summary>Initializes an xsl:comment instruction.</summary>
    public CommentInstruction(BoundExpression? select, XsltInstruction? body, SourceSpan location)
        : base(location)
    {
        Select = select;
        Body = body;
    }

    /// <summary>Compiled @select — null when the body produces the value.</summary>
    public BoundExpression? Select { get; }

    /// <summary>Body (when @select absent).</summary>
    public XsltInstruction? Body { get; }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        string content;
        if (Select is not null)
        {
            content = SimpleContent.Join(Select.Iterate(context, run), " ");
        }
        else if (Body is not null)
        {
            // XSLT 2.0 §5.7.2: the content is atomized and joined with a single space, adjacent text nodes merged.
            SequenceResultReceiver collector = new SequenceResultReceiver(run.NamePool);
            Body.ExecuteTemporary(context, collector, run);
            content = SimpleContent.Join(collector.ToSequence().GetIterator(), " ");
        }
        else
        {
            content = string.Empty;
        }

        receiver.Comment(MakeWellFormed(content));
    }

    // XSLT 2.0 §11.4: a comment may not hold "--" or end with "-" (XML 1.0 §2.5), so the processor inserts a space after any hyphen
    // that is followed by another hyphen or that ends the comment; it is not an error.
    private static string MakeWellFormed(string content)
    {
        if (content.IndexOf('-') < 0)
        {
            return content;
        }

        System.Text.StringBuilder fixedContent = new System.Text.StringBuilder(content.Length + 2);
        for (int i = 0; i < content.Length; i++)
        {
            fixedContent.Append(content[i]);
            if (content[i] == '-' && (i + 1 == content.Length || content[i + 1] == '-'))
            {
                fixedContent.Append(' ');
            }
        }

        return fixedContent.ToString();
    }
}
