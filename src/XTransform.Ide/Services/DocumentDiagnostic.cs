namespace XTransform.Ide.Services;

/// <summary>A problem found in a document's text, at a 1-based line and column.</summary>
/// <param name="Message">What is wrong.</param>
/// <param name="Line">The 1-based line; 0 when the position is unknown.</param>
/// <param name="Column">The 1-based column; 0 when the position is unknown.</param>
internal sealed record DocumentDiagnostic(string Message, int Line, int Column);
