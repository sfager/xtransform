using System;
using System.Collections.Generic;

namespace XTransform.Ide.Services;

/// <summary>What a transformation diagnostic is: a stylesheet's <c>xsl:message</c>, a warning, or an error.</summary>
internal enum TransformSeverity
{
    /// <summary>An <c>xsl:message</c> from the stylesheet.</summary>
    Message,

    /// <summary>A non-fatal advisory from the compiler or the run.</summary>
    Warning,

    /// <summary>A static or dynamic error.</summary>
    Error,
}

/// <summary>Which text a diagnostic's position is in.</summary>
internal enum TransformOrigin
{
    /// <summary>The stylesheet, or a module it includes or imports (see <see cref="TransformDiagnostic.ModuleUri"/>).</summary>
    Stylesheet,

    /// <summary>The source document.</summary>
    Source,
}

/// <summary>One line in the transformation's message list.</summary>
/// <param name="Severity">Message, warning or error.</param>
/// <param name="Code">The W3C error code (<c>XTSE0010</c>); empty for an <c>xsl:message</c>.</param>
/// <param name="Text">What happened.</param>
/// <param name="Origin">Which text the position refers to.</param>
/// <param name="ModuleUri">The stylesheet module the position is in; <see langword="null"/> for the principal stylesheet text or the source.</param>
/// <param name="Line">The 1-based line; 0 when unknown.</param>
/// <param name="Column">The 1-based column; 0 when unknown.</param>
internal sealed record TransformDiagnostic(
    TransformSeverity Severity,
    string Code,
    string Text,
    TransformOrigin Origin,
    string? ModuleUri,
    int Line,
    int Column);

/// <summary>A secondary result document written by <c>xsl:result-document</c>.</summary>
/// <param name="Title">Its <c>href</c>, shown on its tab.</param>
/// <param name="Text">Its text.</param>
/// <param name="Method">The output method it was most likely written with: xml, html or text.</param>
internal sealed record ResultDocument(string Title, string Text, string Method);

/// <summary>The texts to transform. They are the editor's current text, not what is on disk.</summary>
/// <param name="SourceText">The source XML.</param>
/// <param name="SourcePath">The source's file, or <see langword="null"/> when it has none; the base for <c>document()</c> and <c>doc()</c>.</param>
/// <param name="StylesheetText">The stylesheet.</param>
/// <param name="StylesheetPath">The stylesheet's file, or <see langword="null"/>; the base for <c>xsl:include</c> and <c>xsl:import</c>.</param>
/// <param name="Profile">True to time the templates and functions of the run (it costs a little speed).</param>
/// <param name="Debugger">A debugger to run the stylesheet under (the stylesheet is then compiled for debugging), or <see langword="null"/>.</param>
internal sealed record TransformRequest(string SourceText, string? SourcePath, string StylesheetText, string? StylesheetPath, bool Profile = false, IXsltDebugger? Debugger = null);

/// <summary>The outcome of one run.</summary>
/// <param name="Success">True when the stylesheet compiled and the run finished.</param>
/// <param name="Cancelled">True when the user cancelled.</param>
/// <param name="Output">The principal result, serialized per the stylesheet's <c>xsl:output</c>; empty on failure.</param>
/// <param name="Method">The principal output method: xml, html, xhtml or text.</param>
/// <param name="ResultDocuments">The secondary results.</param>
/// <param name="Diagnostics">Compile warnings, <c>xsl:message</c> output, run warnings and the error that stopped the run, in that order.</param>
/// <param name="Elapsed">Compile plus run time.</param>
/// <param name="Profile">Where the time went, when the request asked for it and the run finished; otherwise <see langword="null"/>.</param>
internal sealed record TransformResult(
    bool Success,
    bool Cancelled,
    string Output,
    string Method,
    IReadOnlyList<ResultDocument> ResultDocuments,
    IReadOnlyList<TransformDiagnostic> Diagnostics,
    TimeSpan Elapsed,
    ProfileReport? Profile = null);
