// What the host supplies to one run: where xsl:message output and secondary result documents go.

using System;
using System.IO;
using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>Receives one <c>xsl:message</c>: its text, its content as a document node, whether it terminates, and where it was raised.</summary>
internal delegate void XsltMessageSink(string text, XdmSequence content, bool terminate, SourceSpan location);

/// <summary>The host's destinations for messages and secondary result documents; every member is optional.</summary>
internal sealed class XsltRunHooks
{
    /// <summary>The base URI against which a relative <c>href</c> of xsl:result-document resolves; null for the current directory.</summary>
    public Uri? BaseOutputUri { get; init; }

    /// <summary>True when the principal result is serialized as text, so text from <c>disable-output-escaping</c> can be passed through as it is.</summary>
    public bool RawOutput { get; init; }

    /// <summary>Receives <c>xsl:message</c> output; messages are discarded when null.</summary>
    public XsltMessageSink? MessageSink { get; init; }

    /// <summary>Replaces the serialization parameters of the principal result while nothing has been written to it; returns false when too late.</summary>
    public Func<XsltOutputSettings, bool>? ChangePrincipalSettings { get; init; }

    /// <summary>Opens the destination of a secondary result document; its output is discarded (with a warning) when null.</summary>
    public Func<Uri, Stream>? OpenResultDocument { get; init; }

    /// <summary>Asked before each instruction runs in a stylesheet compiled for debugging; returns false to stop the run.</summary>
    public Func<XsltRunState, XTransform.XPath.DynamicContext, SourceSpan, DebugStaticContext, bool>? DebugStep { get; init; }

    /// <summary>Called when a template or function body is about to run; null when nobody is tracing.</summary>
    public Action<XsltTraceEvent>? TraceEntered { get; init; }

    /// <summary>Called when a template or function body has finished, also when it ended with an error.</summary>
    public Action<XsltTraceEvent>? TraceLeft { get; init; }

    /// <summary>Called when a secondary result document has been written to the stream <see cref="OpenResultDocument"/> returned.</summary>
    public Action<Uri, Stream>? CloseResultDocument { get; init; }
}
