using System.Collections.Generic;
using System.Threading;

namespace XTransform.Ide.Services;

/// <summary>Checks that text is well-formed XML.</summary>
internal interface IXmlChecker
{
    /// <summary>Parses <paramref name="text"/> and reports what is wrong with it. Safe to call from any thread.</summary>
    /// <param name="text">The XML text.</param>
    /// <param name="cancellationToken">Stops a long check.</param>
    /// <returns>No diagnostics when the text is well-formed; otherwise the first error (a parser stops at the first well-formedness error).</returns>
    public IReadOnlyList<DocumentDiagnostic> Check(string text, CancellationToken cancellationToken);
}
