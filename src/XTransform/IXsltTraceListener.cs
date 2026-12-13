namespace XTransform;

/// <summary>
/// Observes the template and function calls of a transformation, for profiling or logging. Calls are made on the thread running the
/// transformation, so an implementation must be quick and must not throw; with no listener set the engine does no tracing work.
/// </summary>
internal interface IXsltTraceListener
{
    /// <summary>A template or function body is about to run.</summary>
    /// <param name="frame">The call.</param>
    public void Entered(XsltTraceFrame frame);

    /// <summary>A template or function body has finished, also when it ended with an error. Calls nest: it matches the latest <see cref="Entered"/> not yet left.</summary>
    /// <param name="frame">The call, as it was given to <see cref="Entered"/>.</param>
    public void Left(XsltTraceFrame frame);
}
