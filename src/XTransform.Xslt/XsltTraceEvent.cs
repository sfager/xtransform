// What the engine tells a host about a template or function call, for profiling and debugging.

using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>The kind of call a trace event describes.</summary>
internal enum XsltTraceKind
{
    /// <summary>An <c>xsl:template</c> body, from <c>xsl:apply-templates</c>, <c>xsl:call-template</c> or <c>xsl:next-match</c>.</summary>
    Template,

    /// <summary>An <c>xsl:function</c> body.</summary>
    Function,
}

/// <summary>One template or function call as it starts or ends.</summary>
internal readonly struct XsltTraceEvent
{
    /// <summary>Initializes an event.</summary>
    public XsltTraceEvent(XsltTraceKind kind, QName? name, string? match, SourceSpan location, SourceSpan callSite, int depth)
    {
        Kind = kind;
        Name = name;
        Match = match;
        Location = location;
        CallSite = callSite;
        Depth = depth;
    }

    /// <summary>Whether this is a template or a function.</summary>
    public XsltTraceKind Kind { get; }

    /// <summary>The template or function name; null for a template with only a match pattern.</summary>
    public QName? Name { get; }

    /// <summary>The match pattern of a template, or null.</summary>
    public string? Match { get; }

    /// <summary>Where the template or function is declared.</summary>
    public SourceSpan Location { get; }

    /// <summary>Where it was called from.</summary>
    public SourceSpan CallSite { get; }

    /// <summary>How many template calls are active, counting this one (1 for the outermost).</summary>
    public int Depth { get; }
}
