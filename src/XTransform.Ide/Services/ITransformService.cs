using System.Threading;
using System.Threading.Tasks;

namespace XTransform.Ide.Services;

/// <summary>Runs a stylesheet against a source document.</summary>
internal interface ITransformService
{
    /// <summary>Compiles the stylesheet and transforms the source. Failures of the stylesheet or the source are reported in the result, not thrown.</summary>
    /// <param name="request">The texts to transform.</param>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <returns>The outcome.</returns>
    public Task<TransformResult> RunAsync(TransformRequest request, CancellationToken cancellationToken);
}
