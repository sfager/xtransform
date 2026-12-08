namespace XTransform.Ide.Services;

/// <summary>The services every document uses, bundled so a document is created with one argument.</summary>
/// <param name="Checker">Checks well-formedness.</param>
/// <param name="Scheduler">Runs the check in the background.</param>
internal sealed record DocumentServices(IXmlChecker Checker, IWorkScheduler Scheduler);
