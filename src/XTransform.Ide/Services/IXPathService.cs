using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace XTransform.Ide.Services;

/// <summary>Evaluates XPath expressions against a source document.</summary>
internal interface IXPathService
{
    /// <summary>Evaluates the expression. Errors in the expression or the source are reported in the result, not thrown.</summary>
    /// <param name="request">What to evaluate.</param>
    /// <param name="cancellationToken">Stops the evaluation.</param>
    /// <returns>The outcome.</returns>
    public Task<XPathQueryResult> EvaluateAsync(XPathRequest request, CancellationToken cancellationToken);

    /// <summary>Reads the namespace declarations on the source's root element, for pre-filling the bindings.</summary>
    /// <param name="sourceText">The source XML.</param>
    /// <returns>The bindings; empty when the source is not well-formed up to its root element.</returns>
    public IReadOnlyList<NamespaceBinding> ReadRootNamespaces(string sourceText);
}
