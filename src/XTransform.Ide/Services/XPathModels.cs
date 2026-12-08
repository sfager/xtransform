using System;
using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>A prefix bound to a namespace URI in the XPath static context. An empty prefix is the default element namespace.</summary>
/// <param name="Prefix">The prefix, or empty for the default element namespace.</param>
/// <param name="Uri">The namespace URI.</param>
internal sealed record NamespaceBinding(string Prefix, string Uri);

/// <summary>What to evaluate and against what. The source is the editor's current text.</summary>
/// <param name="SourceText">The source XML.</param>
/// <param name="SourcePath">The source's file, or <see langword="null"/>; the base for <c>fn:doc</c>.</param>
/// <param name="Expression">The XPath 2.0 expression.</param>
/// <param name="Namespaces">The namespace bindings of the static context.</param>
internal sealed record XPathRequest(string SourceText, string? SourcePath, string Expression, IReadOnlyList<NamespaceBinding> Namespaces);

/// <summary>One item of the result sequence.</summary>
/// <param name="Index">1-based position in the sequence.</param>
/// <param name="Kind">element, attribute, text, comment, processing-instruction, document, namespace, or the atomic type name.</param>
/// <param name="Value">The string value.</param>
/// <param name="Xml">The serialized node, or <see langword="null"/> for an atomic value.</param>
/// <param name="Line">The node's line in the source; 0 when unknown.</param>
/// <param name="Column">The node's column in the source; 0 when unknown.</param>
internal sealed record XPathItem(int Index, string Kind, string Value, string? Xml, int Line, int Column);

/// <summary>An error in the expression or in its evaluation.</summary>
/// <param name="Code">The W3C error code.</param>
/// <param name="Text">What went wrong.</param>
/// <param name="IsStatic"><see langword="true"/> when the expression itself is at fault (its position is in the expression).</param>
/// <param name="Start">0-based offset in the expression; -1 when unknown.</param>
/// <param name="Length">Length of the faulty part of the expression.</param>
/// <param name="InSource"><see langword="true"/> when the error is that the source is not well-formed.</param>
/// <param name="Line">Line in the source when <paramref name="InSource"/>.</param>
/// <param name="Column">Column in the source when <paramref name="InSource"/>.</param>
internal sealed record XPathError(string Code, string Text, bool IsStatic, int Start, int Length, bool InSource, int Line, int Column);

/// <summary>The outcome of one evaluation.</summary>
/// <param name="Items">The result sequence; empty on failure.</param>
/// <param name="Error">The error, or <see langword="null"/> on success.</param>
/// <param name="Cancelled">True when the user cancelled.</param>
/// <param name="Elapsed">Evaluation time.</param>
internal sealed record XPathQueryResult(IReadOnlyList<XPathItem> Items, XPathError? Error, bool Cancelled, TimeSpan Elapsed);
