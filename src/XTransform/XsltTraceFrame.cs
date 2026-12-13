using XTransform.Xdm;

namespace XTransform;

/// <summary>The kind of call an <see cref="XsltTraceFrame"/> describes.</summary>
internal enum XsltTraceFrameKind
{
    /// <summary>An <c>xsl:template</c> body.</summary>
    Template,

    /// <summary>An <c>xsl:function</c> body.</summary>
    Function,
}

/// <summary>One template or function call, as reported to an <see cref="IXsltTraceListener"/>.</summary>
internal sealed class XsltTraceFrame
{
    internal XsltTraceFrame(XsltTraceFrameKind kind, QName? name, string? match, SourceSpan location, SourceSpan callSite, int depth)
    {
        Kind = kind;
        Name = name;
        Match = match;
        Location = location;
        CallSite = callSite;
        Depth = depth;
    }

    /// <summary>Whether the call is of a template or of a function.</summary>
    public XsltTraceFrameKind Kind { get; }

    /// <summary>The template or function name; <see langword="null"/> for a template that has only a <c>match</c> pattern.</summary>
    public QName? Name { get; }

    /// <summary>The <c>match</c> pattern of a template, or <see langword="null"/>.</summary>
    public string? Match { get; }

    /// <summary>Where the template or function is declared in the stylesheet.</summary>
    public SourceSpan Location { get; }

    /// <summary>Where the call was made from; an empty span for a function, whose caller is an XPath expression.</summary>
    public SourceSpan CallSite { get; }

    /// <summary>The number of template calls active when this one started, counting it (1 for the outermost); functions are not counted.</summary>
    public int Depth { get; }
}
