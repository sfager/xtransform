using System.Collections.Generic;
using System.Threading;

namespace XTransform.Ide.Services;

/// <summary>Where a document's schemas come from.</summary>
/// <param name="DocumentPath">The file the document came from (schema hints are relative to it), or <see langword="null"/> for an unsaved document.</param>
/// <param name="SchemaFiles">Schemas the user chose; when there are any they replace the document's own <c>xsi:schemaLocation</c> hints.</param>
internal sealed record SchemaSource(string? DocumentPath, IReadOnlyList<string> SchemaFiles);

/// <summary>What validating a document found.</summary>
/// <param name="SchemaApplied">False when the document names no schema and none was chosen, so nothing was validated.</param>
/// <param name="SchemaName">A short description of the schema used, for the status line.</param>
/// <param name="Diagnostics">The problems found; schema problems (not the document's) have no position.</param>
internal sealed record ValidationOutcome(bool SchemaApplied, string SchemaName, IReadOnlyList<DocumentDiagnostic> Diagnostics);

/// <summary>Validates well-formed XML against XML Schema (XSD).</summary>
internal interface IXmlValidator
{
    /// <summary>Validates <paramref name="text"/>. Safe to call from any thread.</summary>
    /// <param name="text">The XML text; it should be well-formed (check that first).</param>
    /// <param name="source">Where the schemas come from.</param>
    /// <param name="cancellationToken">Stops a long validation.</param>
    /// <returns>What was found.</returns>
    public ValidationOutcome Validate(string text, SchemaSource source, CancellationToken cancellationToken);
}
